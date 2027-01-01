// Exact public v2 wire helpers. Preserve the existing HOLD parser for old responses.
// No route fallback, no token persistence, no response/request logging.
import { portalCatalog, portalAvailability, portalQuery, PORTAL_HOLD_KEY, portalUnresolved, markPortalUnresolved } from './portalBookingIntent.mjs';

// Persist ONLY the generic hold bit. Never dispatch when persistence is unavailable, an
// old marker exists, or the exact write/readback cannot be established in this same turn.
export function tryMarkPortalUnresolved(storage) {
  try {
    if(!storage || portalUnresolved() || storage.getItem(PORTAL_HOLD_KEY)!==null)return false;
    storage.setItem(PORTAL_HOLD_KEY,'1');
    if(storage.getItem(PORTAL_HOLD_KEY)!=='1')return false;
    markPortalUnresolved(); // module bit only; no second storage write
    return true;
  } catch{return false;}
}
export const PROTOCOL = 'receipt-v2';
const paths = Object.freeze({
  preview:'/api/v2/public/booking/preview',
  submit:'/api/v2/public/booking/submit',
  reconcile:'/api/v2/public/booking/reconcile'
});
const keys = (obj,names) => Boolean(obj && typeof obj==='object' && !Array.isArray(obj) &&
  Object.keys(obj).every(k=>names.includes(k)) && names.every(k=>Object.hasOwn(obj,k)));
const wire = r => keys(r,['protocol','proofSha256','result']) && r.protocol===PROTOCOL &&
  keys(r.result,['state','reason','receipt','version','expiresInSeconds','recorded']);
const enabledFlag = raw => raw?.bookingEnabled===true && raw?.bookingProtocol===PROTOCOL;
function acceptableFlag(raw) {
  return enabledFlag(raw) || raw?.bookingEnabled===false &&
    (raw.bookingProtocol===undefined || raw.bookingProtocol===PROTOCOL);
}
export function v2Catalog(raw) {
  if(!acceptableFlag(raw))return null;
  const parsed=portalCatalog({...raw,bookingEnabled:false});
  return parsed ? {...parsed,bookingEnabled:enabledFlag(raw)} : null;
}
export const v2Query = selection => portalQuery(selection)+'&portalProtocol='+PROTOCOL;
export function v2Availability(selection,raw) {
  if(!acceptableFlag(raw))return null;
  const parsed=portalAvailability(selection,{...raw,bookingEnabled:false});
  return parsed ? {...parsed,bookingEnabled:enabledFlag(raw)} : null;
}
export function canonicalProof(proof) {
  if(typeof proof!=='string'||proof.length<1||proof.length>8192||!/^[-_A-Za-z0-9]+$/.test(proof))return false;
  try {
    const raw=atob(proof.replaceAll('-','+').replaceAll('_','/'));
    return btoa(raw).replaceAll('+','-').replaceAll('/','_').replace(/=+$/,'')===proof;
  } catch {return false;}
}
export async function proofSha256(proof) {
  if(!canonicalProof(proof)||!globalThis.crypto?.subtle || typeof TextEncoder!=='function')return null;
  try {
    const digest=await globalThis.crypto.subtle.digest('SHA-256',new TextEncoder().encode(proof));
    return Array.from(new Uint8Array(digest),x=>x.toString(16).padStart(2,'0')).join('').toUpperCase();
  } catch{return null;}
}
export async function acceptPreview(raw,requestStarted,now=()=>performance.now()) {
  if(!wire(raw))return null;const x=raw.result;
  if(x.state!=='preview'||x.reason!==null||x.version!==2||x.expiresInSeconds!==120||x.recorded!==null||!canonicalProof(x.receipt))return null;
  const tag=await proofSha256(x.receipt), deadline=requestStarted+120000;
  return tag && raw.proofSha256===tag && now()<deadline ? Object.freeze({proof:x.receipt,tag,deadline}) : null;
}
export function acceptSubmitted(raw,tag,expectedAt) {
  if(!wire(raw)||!/^[A-F0-9]{64}$/.test(tag || '')||raw.proofSha256!==tag)return null;
  const x=raw.result,r=x.recorded;
  if(x.state!=='submitted'||x.reason!==null||x.receipt!==null||x.version!==null||x.expiresInSeconds!==null||
     !keys(r,['code','requestedAt','submittedStatus'])||typeof r.code!=='string'||!/^AP[0-9]{16}$/.test(r.code)||
     r.requestedAt!==expectedAt||r.submittedStatus!=='Requested')return null;
  return Object.freeze({code:r.code,preferredAt:r.requestedAt,status:'Requested'});
}
export function exactAvailabilityDenied(raw,tag) {
  if(!wire(raw)||!/^[A-F0-9]{64}$/.test(tag || '')||raw.proofSha256!==tag)return false;
  const x=raw.result;
  return x.state==='denied'&&x.reason==='availability-recheck'&&x.receipt===null&&x.version===null&&
     x.expiresInSeconds===null&&x.recorded===null;
}
// Pinned header, fixed same-origin path, one fetch. _vcRefreshRetried prevents the installed
// MiniSSO wrapper from replaying a mutating POST after 401. Timeout/redirect always ambiguous.
export async function portalV2Request(kind,key,body,fetchImpl=globalThis.fetch) {
  if(!Object.hasOwn(paths,kind)||typeof key!=='string'||!key||key!==key.trim())throw new Error('PORTAL_SCOPE');
  const ctl=new AbortController(),timer=setTimeout(()=>ctl.abort(),20000);
  try {
    const res=await fetchImpl(paths[kind],{method:'POST',credentials:'same-origin',cache:'no-store',redirect:'error',
      _vcRefreshRetried:true,headers:{'X-Api-Key':key,'Content-Type':'application/json'},
      body:JSON.stringify(body),signal:ctl.signal});
    if(!res.ok||!(res.headers.get('content-type')||'').toLowerCase().includes('application/json'))
      throw new Error('PORTAL_UNVERIFIED');
    return await res.json();
  } finally{clearTimeout(timer);}
}
