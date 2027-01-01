// Explicit customer portal only. No synthetic choices, reservation, or retry after uncertainty.
export const PORTAL_HOLD_KEY = "minibooking.portal-unresolved";
const validText = v => typeof v === "string" && v.trim().length > 0 && v === v.trim();
const int = v => Number.isSafeInteger(v) && v >= 0;
export const portalHours = Object.freeze(Array.from({length:10},(_,i)=>String(i+8).padStart(2,"0")+":00"));
export function portalCatalog(raw) {
  if (!raw || raw.scopeVerified !== true || raw.bookingEnabled !== false || !Array.isArray(raw.dealers) || !Array.isArray(raw.services)) return null;
  const unique = (rows, key) => rows.every(r => r && validText(r[key]) && validText(r.name)) && new Set(rows.map(r=>r[key])).size === rows.length;
  if (!unique(raw.dealers,"code") || !unique(raw.services,"serviceCode")) return null;
  return {dealers:raw.dealers, services:raw.services};
}
export function portalDate(value) {
  if (typeof value !== "string" || !/^\d{4}-\d{2}-\d{2}$/.test(value)) return false;
  const [y,m,d] = value.split("-").map(Number);
  if (y < 1000 || y > 9998 || m<1 || m>12 || d<1 || d>31) return false;
  const t = new Date(Date.UTC(y,m-1,d));
  return t.getUTCFullYear()===y && t.getUTCMonth()+1===m && t.getUTCDate()===d;
}
export function localPortalDate(now = new Date()) { return [now.getFullYear(),String(now.getMonth()+1).padStart(2,"0"),String(now.getDate()).padStart(2,"0")].join("-"); }
export function portalSelection(catalog,date,dealerCode,serviceCode,today=localPortalDate()) {
  if (!catalog || !portalDate(date) || date<today) return null;
  const dealer=catalog.dealers.find(x=>x.code===dealerCode),service=catalog.services.find(x=>x.serviceCode===serviceCode);
  return dealer && service ? {date,dealer:dealer.code,serviceCode:service.serviceCode,dealerName:dealer.name,serviceName:service.name} : null;
}
export function portalQuery(selection) { return new URLSearchParams({date:selection.date,dealer:selection.dealer,serviceCode:selection.serviceCode,portalAvailability:"true"}).toString(); }
export function portalAvailability(selection,response) {
  if (!selection || !response || response.scopeVerified!==true || response.bookingEnabled!==false || response.date!==selection.date || response.dealer!==selection.dealer || response.serviceCode!==selection.serviceCode || !Array.isArray(response.hours) || !int(response.totalCapacityPerSlot)) return null;
  if (response.state==="unavailable") return response.totalCapacityPerSlot===0 && response.hours.length===0 ? {state:"unavailable",hours:[],capacity:0}:null;
  if (response.state!=="ready" || response.serviceName!==selection.serviceName || !validText(response.requiredBayType) || response.hours.length!==portalHours.length) return null;
  if (!response.hours.every((h,i)=>h && h.hour===portalHours[i] && int(h.capacity) && int(h.booked) && int(h.available) && h.capacity<=response.totalCapacityPerSlot && h.available<=h.capacity)) return null;
  return {state:"ready",hours:response.hours.map(h=>({hour:h.hour,capacity:h.capacity,booked:h.booked,available:h.available})),capacity:response.totalCapacityPerSlot};
}
export function portalHourAvailable(availability,hour,selection,now=new Date()) {
  if (!selection || !portalHours.includes(hour) || availability?.state!=="ready") return false;
  const localNow=localPortalDate(now)+"T"+String(now.getHours()).padStart(2,"0")+":"+String(now.getMinutes()).padStart(2,"0");
  return (selection.date+"T"+hour)>localNow && availability.hours.some(h=>h.hour===hour && h.available>0);
}
export function portalDraft(form,selection,hour,availability,now) {
  if (!portalHourAvailable(availability,hour,selection,now) || !form || form.consentAccepted!==true ||
      typeof form.customerName!=="string" || !form.customerName.trim() || typeof form.phone!=="string" || !form.phone.trim()) return null;
  const body={customerName:form.customerName,phone:form.phone,plate:form.plate||"",vin:form.vin||"",dealerCode:selection.dealer,serviceCode:selection.serviceCode,serviceType:selection.serviceName,note:form.note||"",preferredAt:selection.date+"T"+hour+":00",channelCode:"Portal",consentAccepted:true,portalConsentConfirmed:true};
  return Object.freeze({body:Object.freeze(body),selection:Object.freeze({...selection}),hour});
}
export function portalRejected(response) { return response?.accepted===false && response.reason==="availability-recheck" && !Object.hasOwn(response,"code") && !Object.hasOwn(response,"status") && !Object.hasOwn(response,"preferredAt"); }
export function portalReceipt(draft,response) {
  return Boolean(draft && response && !Object.hasOwn(response,"accepted") && !Object.hasOwn(response,"reason") && response.status==="Requested" && typeof response.code==="string" && /^AP[0-9]{16}$/.test(response.code) && response.preferredAt===draft.body.preferredAt);
}
export function createPortalOwner() { let epoch=0;return {invalidate(){epoch+=1},begin(){return ++epoch},isCurrent(ticket){return ticket===epoch}}; }
let unresolved=false;
export function portalUnresolved(storage) { try { return unresolved || storage?.getItem(PORTAL_HOLD_KEY)==="1"; } catch { return unresolved; } }
export function markPortalUnresolved(storage) { unresolved=true;try { storage?.setItem(PORTAL_HOLD_KEY,"1"); } catch {} }
export function clearPortalUnresolved(storage) { unresolved=false;try { storage?.removeItem(PORTAL_HOLD_KEY); } catch {} }
