import React, { memo, useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { useLocation, useNavigate } from 'react-router-dom';
import { api, getApiKey, fmtDT, fmtMoney, APPT_STATUS_META } from '../api';
import { Icon, PaginationBar } from '../components/UiKit';
import { useVinaPageExport } from '../vinacore-ui';
import './dashboard-workspace.css';
import { suiteMotionSnapshot, useSuiteMotionPolicy } from '../components/suiteMotion.jsx';

const HOURS = Array.from({length:10},(_,i)=>i+8);
const GONE = ['Cancelled','NoShow','Rescheduled'];
const WAITING = ['Requested','Confirmed'];
const AT_SHOP = ['CheckedIn','AssignedBayAndTech','InService','QualityCheck','ReadyForPickup'];
const ymd = d=>d.toLocaleDateString('sv-SE');
const readableDay = d=>new Intl.DateTimeFormat('vi-VN',{weekday:'long',day:'2-digit',month:'2-digit',year:'numeric'}).format(d);
const hhmm=v=>v?v.slice(11,16):'—';
const wallHour=v=>Number(v.slice(11,13));
const wallDateTime=v=>v?v.slice(0,10).split('-').reverse().join('/')+' '+hhmm(v):'—';
const hourLabel=h=>String(h).padStart(2,'0')+':00';
const safe=x=>x==null||x===''?'—':x;
const money=x=>x==null?'—':fmtMoney(x);
const integer=x=>Number.isInteger(x)&&x>=0;
const validAt=x=>typeof x==='string'&&/^\d{4}-\d{2}-\d{2}T(?:[01]\d|2[0-3]):[0-5]\d/.test(x)&&Number.isFinite(Date.parse(x))&&new Date(x.slice(0,10)+'T00:00:00Z').toISOString().slice(0,10)===x.slice(0,10);
const statusText=a=>a.statusText||APPT_STATUS_META[a.status]?.label||safe(a.status);
const tone=s=>['Done','ReadyForPickup'].includes(s)?'ok':['Requested','QualityCheck','Waitlisted'].includes(s)?'wait':['NoShow','Cancelled','Rescheduled'].includes(s)?'stop':'work';
const statKeys=['requested','confirmed','checkedIn','assigned','inService','qualityCheck','readyForPickup','done','noShow','latePending','testDrivesOpen','notificationsQueued','recallPending','waitlisted','baysActive','engineersActive'];
const statsValid=r=>r&&statKeys.every(k=>integer(r[k]))&&(r.showUpRatePct===null||(Number.isFinite(r.showUpRatePct)&&r.showUpRatePct>=0&&r.showUpRatePct<=100));
const uniqueCodes=items=>items.every(x=>x&&typeof x.code==='string'&&x.code.trim()&&typeof x.status==='string'&&x.status.trim())&&new Set(items.map(x=>x.code)).size===items.length;
const validDay=(r,date)=>r?.date===date&&Array.isArray(r.slots)&&r.count===r.slots.length&&uniqueCodes(r.slots)&&r.slots.every(x=>validAt(x.time)&&x.time.slice(0,10)===date);
const validList=(r,page,pageSize)=>Array.isArray(r?.items)&&integer(r.total)&&r.totalPages===Math.max(1,Math.ceil(r.total/pageSize))&&r.page===Math.min(page,r.totalPages)&&r.pageSize===pageSize&&r.count===r.items.length&&r.items.length===Math.min(pageSize,Math.max(0,r.total-(r.page-1)*pageSize))&&uniqueCodes(r.items)&&r.items.every(x=>Number.isSafeInteger(x.id)&&x.id>0&&validAt(x.preferredAt))&&new Set(r.items.map(x=>x.id)).size===r.items.length;
const EMPTY_LIST=Object.freeze([]);
const TODO=[
  {key:'latePending',text:'Lịch quá giờ hẹn',detail:'Đối chiếu Hàng chờ (tối đa 25 lịch/trạng thái)',icon:'clock',to:'/waitlist',tone:'stop'},
  {key:'requested',text:'Lịch chờ xác nhận',detail:'Yêu cầu mới hoặc đang chờ',icon:'calendar',to:'/appointments?status=Requested',tone:'wait'},
  {key:'notificationsQueued',text:'Tin nhắc chờ hoặc lỗi',detail:'Hàng đợi xử lý thông báo',icon:'bell',to:'/notifications',tone:'wait'},
  {key:'waitlisted',text:'Khách trong hàng chờ',detail:'Xem phương án bố trí',icon:'users',to:'/waitlist',tone:'work'},
  {key:'recallPending',text:'Triệu hồi chưa hoàn tất',detail:'Theo dõi xe cần xử lý',icon:'shield',to:'/recall-booking',tone:'wait'}
];
const WORKFLOW=[
  ['Tiếp nhận','CSKH','/appointments?status=Requested',[['Lịch lái thử','/test-drives']]],
  ['Kiểm tra khoang và KTV','Điều phối','/dispatch',[['Nhắc hẹn','/notifications'],['Danh sách chờ','/waitlist']]],
  ['Xác nhận và nhắc hẹn','CSKH','/notifications',[['Check-in','/dispatch'],['Trễ / dời lịch','/noshow-waitlist']]],
  ['Tiếp đón / phân công','Cố vấn dịch vụ','/dispatch',[]],
  ['Trễ hẹn và hàng chờ','Điều phối','/waitlist',[['Bảng điều phối','/dispatch'],['No-show / hủy','/noshow-waitlist']]],
  ['Kiểm tra Recall / RO','Kỹ thuật','/recall-booking',[['Tra cứu xe','/masters/vehicles'],['Báo cáo','/reports']]],
  ['Hiệu suất và Show-up','Quản lý','/reports',[]]
];

// A local view owner, not an authorization receipt. The legacy authenticated GETs
// remain authoritative; no new identity/tenant lookup or write capability is introduced.
const VIEW_TTL=60_000;
const rawDashboardRoute=()=>window.location.pathname+window.location.search+window.location.hash;
const currentKey=()=>{try{return getApiKey();}catch{return '';}};
const captureOwner=(route,seq)=>({route,key:currentKey(),seq,enabled:route===rawDashboardRoute()&&!document.hidden});
const ownerCurrent=o=>!!o?.enabled&&!!o.key&&o.route===rawDashboardRoute()&&o.key===currentKey()&&!document.hidden;
function useDashboardOwner(){
  const loc=useLocation(),route=loc.pathname+loc.search+loc.hash;
  const [scope,setScope]=useState(()=>captureOwner(route,0));
  const ref=useRef(scope);ref.current=scope;
  const invalidate=useCallback(()=>setScope(prev=>prev.enabled?{...prev,enabled:false,seq:prev.seq+1}:prev),[]);
  const renew=useCallback(()=>setScope(prev=>captureOwner(route,prev.seq+1)),[route]);
  useEffect(()=>{if(ref.current.route!==route)renew();},[route,renew]);
  useEffect(()=>{
    const visibility=()=>{if(document.hidden)invalidate();};
    const check=()=>{if(ref.current.enabled&&!ownerCurrent(ref.current))invalidate();};
    const timer=setInterval(check,400);
    window.addEventListener('storage',invalidate);window.addEventListener('pagehide',invalidate);
    window.addEventListener('popstate',invalidate);window.addEventListener('hashchange',invalidate);
    window.addEventListener('focus',check);document.addEventListener('visibilitychange',visibility);
    return()=>{clearInterval(timer);window.removeEventListener('storage',invalidate);window.removeEventListener('pagehide',invalidate);
      window.removeEventListener('popstate',invalidate);window.removeEventListener('hashchange',invalidate);
      window.removeEventListener('focus',check);document.removeEventListener('visibilitychange',visibility);};
  },[invalidate]);
  return {scope,ready:scope.route===route&&ownerCurrent(scope),renew};
}

// One accepted response per exact URL, view generation and local key. Late A-B-A
// replies and expired views never become current even when the URL repeats.
function useFeed(url,refreshKey,valid,owner) {
  const [revision,bump]=useState(0);
  const scope=url+'|'+String(refreshKey)+'|'+revision+'|'+owner.scope.seq;
  const [generation,setGeneration]=useState({scope,seq:0});
  const current=generation.scope===scope?generation:{scope,seq:generation.seq+1};
  if(current!==generation)setGeneration(current);
  const key=scope+'|'+current.seq;
  const [result,setResult]=useState({key:'',phase:'pending',data:null});
  const enabled=owner.ready;
  useEffect(()=>{
    if(!enabled)return;
    const captured=owner.scope, expiresAt=Date.now()+VIEW_TTL;
    let active=true;
    const timer=setTimeout(()=>{if(active)setResult({key,phase:'expired',data:null});},VIEW_TTL);
    api(url,{cache:'no-store',noReplay:true}).then(data=>{
      if(!active||!ownerCurrent(captured)||Date.now()>=expiresAt)return;
      if(!valid(data))throw new Error('Dữ liệu không khớp');
      setResult({key,phase:'ready',data,expiresAt});
    }).catch(()=>{if(active&&ownerCurrent(captured)&&Date.now()<expiresAt)setResult({key,phase:'error',data:null});});
    return()=>{active=false;clearTimeout(timer);};
  },[key,url,valid,enabled]);
  const reload=useCallback(()=>{if(!ownerCurrent(owner.scope))owner.renew();else bump(n=>n+1);},[owner.scope,owner.renew]);
  const ready=enabled&&result.key===key&&result.phase==='ready'&&Date.now()<result.expiresAt;
  return {key,ready,phase:!enabled?'held':result.key!==key?'pending':ready?'ready':result.phase==='ready'?'expired':result.phase,
    data:ready?result.data:null,reload,expiresAt:ready?result.expiresAt:null};
}

// Bounded local material feedback. It deliberately does not depend on the older
// C dispatch stylesheet or modify global listeners/animation state.
const materialMotion={
  onPointerMove:e=>{
    if(e.pointerType==='touch'||!(suiteMotionSnapshot()&2)||!window.matchMedia('(hover: hover) and (pointer: fine)').matches)return;
    const el=e.currentTarget,r=el.getBoundingClientRect();
    el.style.setProperty('--mbd-px',(e.clientX-r.left)+'px');el.style.setProperty('--mbd-py',(e.clientY-r.top)+'px');
  },
  onPointerDown:e=>{
    if(e.button!==0||!(suiteMotionSnapshot()&2))return;
    const el=e.currentTarget,r=el.getBoundingClientRect(),wave=el.querySelector(':scope > .mbd-wave');
    if(!wave?.animate)return;
    el.style.setProperty('--mbd-px',(e.clientX-r.left)+'px');el.style.setProperty('--mbd-py',(e.clientY-r.top)+'px');
    wave.getAnimations().forEach(a=>a.cancel());
    wave.animate([{opacity:.55,transform:'translate(-50%,-50%) scale(.12)'},{opacity:0,transform:'translate(-50%,-50%) scale(1.7)'}],
      {duration:400,easing:'cubic-bezier(.12,.72,.22,1)'});
  }
};

function FeedState({feed,unit}){
  return <div className="mbd-feed-state" data-phase={feed.phase} role="status" aria-live="polite">
    {feed.phase==='pending'?<><i aria-hidden="true"/> Đang tải {unit}…</>:feed.ready?<span className="mbd-ready">Đã tải {unit}</span>:<><span>{feed.phase==='held'||feed.phase==='expired'?'Phiên xem đã đổi hoặc hết hiệu lực.':'Chưa tải được '+unit+'.'}</span><button type="button" onClick={feed.reload}>Đọc lại</button></>}
  </div>;
}

const HourLens=memo(function HourLens({counts,selected,setSelected,ready}){
  const labels=[...HOURS.map(hourLabel),'Ngoài ca'],refs=useRef([]);
  const maximum=ready?Math.max(1,...counts):1;
  function keys(e,i){
    const two=window.matchMedia('(max-width:900px)').matches;
    const n=e.key==='ArrowRight'?Math.min(10,i+1):e.key==='ArrowLeft'?Math.max(0,i-1):e.key==='Home'?0:e.key==='End'?10:
      e.key==='ArrowDown'&&two?(i<5?i+6:i):e.key==='ArrowUp'&&two?(i>=6?i-6:i):null;
    if(n==null)return;e.preventDefault();setSelected(n);refs.current[n]?.focus({preventScroll:true});
  }
  const at=selected==null?0:selected;
  return <div className="mbd-hours" role="group" aria-label="Số lịch theo giờ. Dùng phím mũi tên, Home, End." data-selected={selected!=null} style={{'--mbd-hour':at,'--mbd-col':at%6,'--mbd-row':Math.floor(at/6)}}>
    <i className="mbd-lens-travel" aria-hidden="true"/>
    {labels.map((name,i)=><button key={i} type="button" ref={el=>refs.current[i]=el} className="mbd-hour" aria-pressed={selected===i} tabIndex={at===i?0:-1} aria-label={'Lọc '+name+(ready?' · '+counts[i]+' lịch':'')} onKeyDown={e=>keys(e,i)} onClick={()=>setSelected(i)}>
      <strong>{name}</strong><span>{ready?counts[i]:'—'}</span>
      <i className="mbd-meter" aria-hidden="true"><b style={{transform:'scaleY('+(ready?counts[i]/maximum:0)+')'}}/></i>
    </button>)}
  </div>;
});

function Ghost({items=4,phase}){return <div className="mbd-ghost" data-loading={phase==='pending'} aria-hidden="true">{Array.from({length:items},(_,i)=><i key={i}/>)}</div>}

const DailyActivity=memo(function DailyActivity({feed,date,day,selected,onSelect,setSelected,openDay}){
  const current=selected===null?day.live:selected===10?day.live.filter(a=>!HOURS.includes(wallHour(a.time))):day.live.filter(a=>wallHour(a.time)===HOURS[selected]);
  const label=selected===null?'Cả ngày':selected===10?'Ngoài 08–17 giờ':hourLabel(HOURS[selected]);
  return <section className="mbd-activity" aria-labelledby="mbd-day">
    <div className="mbd-pane-head"><div><h2 id="mbd-day">Nhịp lịch trong ngày</h2><p>Theo giờ bắt đầu; không gồm hủy, no-show, đã dời. Không phải công suất trống.</p></div><button type="button" className="mbd-command" onClick={openDay}>Mở lịch ngày <Icon name="chevron-right" size={14}/></button></div>
    <HourLens counts={day.counts} selected={selected} setSelected={setSelected} ready={feed.ready}/>
    <div className="mbd-activity-caption"><span className="mbd-clock-label"><Icon name="clock" size={17}/><b>{label}</b> {feed.ready&&<small>{current.length} lịch</small>}</span><button type="button" onClick={()=>setSelected(null)} className="mbd-text" aria-pressed={selected===null}>Cả ngày</button></div>
    <FeedState feed={feed} unit="lịch ngày"/>
    <div className="mbd-activity-list" tabIndex={0} role="region" aria-label={'Diễn biến '+label}>
      {!feed.ready&&<Ghost phase={feed.phase}/>}
      {feed.ready&&current.length===0&&<p className="mbd-empty">Không có lịch trong khung này.</p>}
      {feed.ready&&current.slice(0,12).map(a=><button type="button" key={a.code} className="mbd-day-row" data-tone={tone(a.status)} onClick={e=>onSelect('day',a.code,e.currentTarget)}>
        <time dateTime={a.time}>{hhmm(a.time)}</time>
        <span><b>{safe(a.customerName)}</b><small>{safe(a.serviceType)}</small></span>
        <span className="mbd-row-state"><small>{statusText(a)}</small>{day.late.has(a.code)&&<small className="mbd-overdue">Đã qua giờ theo thiết bị</small>}</span><Icon name="chevron-right" size={14}/>
      </button>)}
    </div>
    <div className="mbd-footnote">{feed.ready&&current.length>12?('Đang hiển thị 12/'+current.length+' lịch theo thứ tự thời gian.'):('Ngày theo thiết bị '+date.split('-').reverse().join('/')+' · Giờ hẹn theo dữ liệu')}</div>
  </section>;
});

const TaskQueue=memo(function TaskQueue({feed,onNavigate}){
  return <section className="mbd-priority" aria-labelledby="mbd-task-title">
    <div className="mbd-pane-head"><div><h2 id="mbd-task-title">Việc cần xem</h2><p>Toàn tổ chức · mọi ngày</p></div></div>
    <FeedState feed={feed} unit="số liệu tổ chức"/>
    <ul className="mbd-tasks">
      {TODO.map(t=>{const n=feed.data?.[t.key];return <li key={t.key}><button type="button" onClick={()=>onNavigate(t.to)} data-tone={n>0?t.tone:'quiet'}>
        <span className="mbd-task-icon" aria-hidden="true"><Icon name={t.icon} size={20}/></span><span><strong>{t.text}</strong><small>{t.detail}</small></span><b className="mbd-task-number">{n==null?'—':n}</b><Icon name="chevron-right" size={14}/>
      </button></li>})}
    </ul>
    <div className="mbd-queue-links"><button type="button" onClick={()=>onNavigate('/dispatch')} className="mbd-command"><Icon name="grid" size={16}/> Điều phối xưởng</button><button type="button" onClick={()=>onNavigate('/reports')} className="mbd-text">Báo cáo hiệu suất <Icon name="chevron-right" size={13}/></button></div>
  </section>;
});

const LatestList=memo(function LatestList({feed,onSelect,setPage,setPageSize,onNew,rootRef}){
  const items=feed.data?.items||EMPTY_LIST;
  return <section className="mbd-latest" aria-labelledby="mbd-latest-title">
    <div className="mbd-pane-head"><div><h2 id="mbd-latest-title">Hàng đợi lịch hẹn</h2><p>Mọi ngày · xếp theo giờ hẹn giảm dần</p></div><button type="button" className="mbd-command" onClick={onNew}><Icon name="plus" size={16}/> Đặt lịch mới</button></div>
    <FeedState feed={feed} unit="hàng đợi"/>
    <div className="mbd-latest-head" aria-hidden="true"><span>Giờ hẹn / Mã lịch</span><span>Khách và xe</span><span>Khoang / KTV</span><span>Trạng thái</span><span/></div>
    <div className="mbd-latest-list" tabIndex={0} ref={rootRef} role="region" aria-label="Hàng đợi lịch hẹn">
      {!feed.ready&&<Ghost items={6} phase={feed.phase}/>}
      {feed.ready&&items.length===0&&<p className="mbd-empty">Chưa có lịch hẹn nào.</p>}
      {items.map(a=><button type="button" key={a.code} className="mbd-latest-row" data-tone={tone(a.status)} onClick={e=>onSelect('list',a.code,e.currentTarget)} aria-label={'Xem hồ sơ '+a.code+' · '+safe(a.customerName)+' · '+statusText(a)}>
        <span><b>{fmtDT(a.preferredAt)}</b><small>{a.code} · {safe(a.dealerCode)}</small></span>
        <span><b>{safe(a.customerName)}</b><small>{safe(a.plate)} · {safe(a.serviceType)}</small></span>
        <span className="mbd-row-bay"><b>{safe(a.bayCode)}</b><small>{safe(a.engineer)}</small></span>
        <span className="mbd-status">{statusText(a)}</span><Icon name="chevron-right" size={15}/>
      </button>)}
    </div>
    <div className="mbd-pagination">{feed.ready?<PaginationBar page={feed.data.page} pageSize={feed.data.pageSize} total={feed.data.total} totalPages={feed.data.totalPages} onPageChange={setPage} onPageSizeChange={setPageSize}/>:<span>Phân trang sau khi dữ liệu tải xong.</span>}</div>
  </section>;
});

function Inspector({item,onClose,onDetail,onAction,dialog,source}){
  const closing=useRef(false);
  const close=immediate=>{
    const el=dialog.current;
    if(!el?.open)return;
    if(immediate||window.matchMedia('(prefers-reduced-motion: reduce)').matches||!el.animate){el.close();return;}
    if(closing.current)return;closing.current=true;
    const slide=window.matchMedia('(max-width:900px)').matches?'translateY(24%)':'translateX(35%)';
    el.animate([{opacity:1,transform:'none'},{opacity:0,transform:slide}],{duration:200,easing:'ease-out',fill:'forwards'}).finished.catch(()=>{}).then(()=>{if(el.isConnected&&el.open)el.close();});
  };
  const allFields=source==='list';
  const actionName=item.status==='Requested'?'Xác nhận':item.status==='Confirmed'?'Check-in':AT_SHOP.includes(item.status)?'Hoàn tất':null;
  const actionKey=item.status==='Requested'?'confirm':item.status==='Confirmed'?'checkin':AT_SHOP.includes(item.status)?'done':null;
  const data=[['Mã lịch',item.code],['Khách hàng',item.customerName],['Dịch vụ',item.serviceType],['Giờ hẹn',allFields?fmtDT(item.preferredAt):wallDateTime(item.time)]];
  if(allFields)data.push(['Biển số',item.plate],['Khoang',item.bayCode],['Kỹ thuật viên',item.engineer],['Chi nhánh',item.dealerCode],['SĐT',item.phone],['Số RO',item.roNo],['Dự toán',money(item.estimatedCost)]);
  return <dialog className="mbd-inspector" data-tone={tone(item.status)} ref={dialog} aria-labelledby="mbd-inspect-title"
      onClose={onClose} onCancel={e=>{e.preventDefault();close(false);}} onClick={e=>{if(e.target!==e.currentTarget)return;const r=e.currentTarget.getBoundingClientRect();if(e.clientX<r.left||e.clientX>r.right||e.clientY<r.top||e.clientY>r.bottom)close(false);}}>
    <div className="mbd-inspect-band"><span><Icon name="calendar" size={18}/> {statusText(item)}</span><button type="button" autoFocus aria-label="Đóng xem nhanh lịch hẹn" onClick={()=>close(false)}><Icon name="x" size={18}/></button></div>
    <h2 id="mbd-inspect-title">{safe(allFields?(item.plate||item.code):item.code)}</h2><p>{safe(item.serviceType)}</p>
    <dl>{data.map(([k,v])=><div key={k}><dt>{k}</dt><dd>{safe(v)}</dd></div>)}</dl>
    <button type="button" className="mbd-primary" onClick={()=>{close(true);onDetail(item.code);}}>Mở hồ sơ lịch hẹn <Icon name="chevron-right" size={15}/></button>
    {allFields&&actionName&&<button type="button" className="mbd-command" onClick={()=>{close(true);onAction(item,actionKey);}}>{actionName}</button>}
  </dialog>;
}

export default function DashboardPage({onOpenNew,onOpenDetail,onOpenAction,refreshKey}){
  const nav=useNavigate(),owner=useDashboardOwner();
  const motionRoot=useRef(null),motionPolicy=useSuiteMotionPolicy();
  useEffect(()=>{
    const stop=()=>motionRoot.current?.querySelectorAll('.mbd-wave').forEach(w=>w.getAnimations?.().forEach(a=>a.cancel()));
    if(!(motionPolicy&2))stop();
    return stop;
  },[motionPolicy]);
  const [page,setPage]=useState(1),[pageSize,setPageSize]=useState(15),[hour,setHour]=useState(null);
  const date=ymd(new Date());
  const validateDay=useCallback(r=>validDay(r,date),[date]);
  const validateList=useCallback(r=>validList(r,page,pageSize),[page,pageSize]);
  const statsFeed=useFeed('/api/stats',refreshKey,statsValid,owner);
  const dayFeed=useFeed('/api/calendar?date='+encodeURIComponent(date),refreshKey,validateDay,owner);
  const listFeed=useFeed('/api/appointments?page='+page+'&pageSize='+pageSize,refreshKey,validateList,owner);
  const stats=statsFeed.data;
  // Keep CalendarAsync order; the server's calendar sequence is authoritative.
  const day=useMemo(()=>{
    const live=(dayFeed.data?.slots||[]).filter(a=>!GONE.includes(a.status));
    const now=Date.now(), counts=Array(11).fill(0),late=new Set();
    let next=null;
    for(const a of live){const when=new Date(a.time),h=wallHour(a.time),index=HOURS.indexOf(h);counts[index<0?10:index]++;
      if(WAITING.includes(a.status)){if(+when<now)late.add(a.code);else if(!next)next=a;}}
    return {live,counts,late,next};
  },[dayFeed.data]);
  const inProgress=stats?stats.checkedIn+stats.assigned+stats.inService+stats.qualityCheck+stats.readyForPickup:null;
  const [selection,setSelection]=useState(null), dialog=useRef(null),opener=useRef(null),listRoot=useRef(null),fallback=useRef(null);
  const selectedFeed=selection?.source==='day'?dayFeed:listFeed;
  const item=selection&&selectedFeed.ready&&selection.key===selectedFeed.key?(selection.source==='day'?day.live:selectedFeed.data.items).find(a=>a.code===selection.code):null;
  const actionCurrent=useRef(null);actionCurrent.current={selection,item,feed:selectedFeed,owner:owner.scope};
  useEffect(()=>()=>{actionCurrent.current=null;},[]);
  const selectedCurrent=()=>{const a=actionCurrent.current;return a?.selection&&a.item&&a.feed.ready&&a.selection.key===a.feed.key&&ownerCurrent(a.owner)&&Date.now()<a.feed.expiresAt?a:null;};
  const safeDetail=code=>{const a=selectedCurrent();if(a&&a.item.code===code)onOpenDetail(code);};
  const safeAction=(appt,action)=>{const a=selectedCurrent();if(a&&a.selection.source==='list'&&a.item.id===appt.id&&a.item.code===appt.code&&a.item.status===appt.status)onOpenAction(appt,action);};
  const select=useCallback((source,code,button)=>{
    const feed=source==='day'?dayFeed:listFeed;
    if(!feed.ready||!ownerCurrent(owner.scope)||Date.now()>=feed.expiresAt)return;
    opener.current=button;setSelection({source,code,key:feed.key});
  },[dayFeed.key,dayFeed.ready,listFeed.key,listFeed.ready,owner.scope]);
  const restore=()=>{(opener.current?.isConnected?opener.current:fallback.current)?.focus({preventScroll:true});setSelection(null);};
  useEffect(()=>{
    if(!selection)return;
    if(!item){restore();return;}
    const el=dialog.current;
    if(el&&!el.open){if(typeof el.showModal==='function')el.showModal();else{safeDetail(item.code);setSelection(null);}}
  },[selection,item,listFeed.key,dayFeed.key]);
  const openDay=useCallback(()=>nav('/appointments?date='+date),[nav,date]);
  const doNew=useCallback(()=>onOpenNew(),[onOpenNew]);
  const reloadAll=()=>{setSelection(null);owner.renew();};
  const handleSize=useCallback(size=>{setPageSize(size);setPage(1);},[]);
  // The current canonical App does not permit dashboard export. Keep it unregistered.
  useVinaPageExport(null);
  return <div ref={motionRoot} className="dashboard-workspace" aria-label="Tổng quan xưởng">
    <header className="mbd-head">
      <div className="mbd-title"><span className="mbd-mark" aria-hidden="true"><Icon name="dashboard" size={31}/></span><div><small>MiniBooking / Vận hành</small><h1>Tổng quan xưởng</h1><p>{readableDay(new Date(date+'T12:00:00'))}</p></div></div>
      <div className="mbd-actions"><button type="button" ref={fallback} className="mbd-command" onClick={reloadAll}><Icon name="clock" size={16}/> Làm mới</button><button type="button" className="mbd-primary mbd-material" {...materialMotion} onClick={doNew}><span className="mbd-wave" aria-hidden="true"/><Icon name="plus" size={17}/> Đặt lịch mới</button></div>
    </header>
    <div className="mbd-sheet">
      <div className="mbd-summary">
        <section className="mbd-today" aria-label="Lịch ngày hiện tại">
          <small>Hôm nay · {date.split('-').reverse().join('/')}</small><div className="mbd-today-main"><strong>{dayFeed.ready?day.live.length:'—'}</strong><span>Lịch hẹn trong ngày</span></div>
          <p>{!dayFeed.ready?(dayFeed.phase==='error'?'Chưa tải được lịch ngày.':'Chưa đọc được lịch kế tiếp…'):day.next?('Theo đồng hồ thiết bị tại lúc tải '+hhmm(day.next.time)+' · '+safe(day.next.customerName)+' · '+safe(day.next.serviceType)):'Không có lịch chờ tiếp theo theo đồng hồ thiết bị.'}</p>
        </section>
        <section className="mbd-org" aria-label="Số liệu tổ chức mọi ngày">
          <small>Toàn tổ chức · mọi ngày</small>
          <dl className="mbd-figures">
            <div><dt>Hồ sơ đang phục vụ</dt><dd>{inProgress==null?'—':inProgress}</dd></div>
            <div><dt>Tỷ lệ khách đến (Show-up)</dt><dd>{!stats?'—':stats.showUpRatePct==null?'Chưa có':stats.showUpRatePct+'%'}</dd></div>
            <div><dt>Khoang / KTV đang hoạt động</dt><dd>{stats?stats.baysActive+' / '+stats.engineersActive:'—'}</dd></div>
          </dl>
          <p>Show-up = lượt đã đến / (lượt đã đến + no-show). Không đo đúng giờ hay khoang rảnh.</p>
        </section>
      </div>
      <div className="mbd-command-grid">
        <DailyActivity feed={dayFeed} date={date} day={day} selected={hour} onSelect={select} setSelected={setHour} openDay={openDay}/>
        <TaskQueue feed={statsFeed} onNavigate={nav}/>
      </div>
      <LatestList feed={listFeed} onSelect={select} setPage={setPage} setPageSize={handleSize} onNew={doNew} rootRef={listRoot}/>
      <details className="mbd-workflow"><summary><Icon name="layers" size={18}/> Các bước vận hành xưởng <span>7 bước</span></summary>
        <ol>{WORKFLOW.map(([label,role,to,links],i)=><li key={label}><span className="mbd-step-no">{i+1}</span><button type="button" onClick={()=>nav(to)}><strong>{label}</strong><small>{role}</small></button><div>{links.map(([name,to])=><button type="button" key={name} className="mbd-text" onClick={()=>nav(to)}>{name}</button>)}</div></li>)}</ol>
      </details>
    </div>
    {item&&<Inspector item={item} source={selection.source} dialog={dialog} onClose={restore} onDetail={safeDetail} onAction={safeAction}/>}
  </div>;
}
