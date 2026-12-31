import React, {memo, useCallback, useMemo, useRef, useSyncExternalStore} from 'react';
import {Icon} from '../components/UiKit';

export const HOURS = Array.from({length:10},(_,i)=>8+i);
export const hourLabel=h=>String(h).padStart(2,'0')+':00';
const label=(r,mode)=>mode==='bay'?r.bayType+' · '+r.capacityPerSlot+' suất · '+r.utilizationPct+'% tải':r.shiftTime+' · '+r.allocationPct+'% tải';
const FORMATTER=new Intl.DateTimeFormat('vi-VN',{hour:'2-digit',minute:'2-digit'});
const readableTime=x=>x?FORMATTER.format(new Date(x)):'—';
const tone=(s)=>['QualityCheck','Requested'].includes(s)?'wait':['ReadyForPickup','Done'].includes(s)?'ok':'work';

// Position each appointment once, clipping only its visual span at the edges of the shift.
// A second overlapping appointment gets a second physical lane, not a new "hourly" duplicate.
function pack(items,date) {
  const first=+new Date(date+'T08:00:00'), ms=3600000;
  const spans=(items||[]).map(a=>({
      a,start:Math.max(0,(+new Date(a.preferredAt)-first)/ms),end:Math.min(10,(+new Date(a.plannedEndAt)-first)/ms)
    }))
    .filter(e=>e.start<e.end).sort((a,b)=>a.start-b.start||a.end-b.end||String(a.a.code).localeCompare(String(b.a.code)));
  const ends=[];
  for(const s of spans){
    let i=ends.findIndex(e=>e<=s.start);if(i<0)i=ends.length;ends[i]=s.end;s.lane=i;
    const {a}=s;
    s.from=readableTime(a.preferredAt);s.to=readableTime(a.plannedEndAt);
    s.caption=[a.code,a.plate,a.customerName,a.serviceType,s.from+'–'+s.to,a.statusText||a.status].filter(Boolean).join(' · ');
    s.tone=tone(a.status);
    s.style={left:s.start*10+'%',width:(s.end-s.start)*10+'%',top:9+i*39};
  }
  return {spans,count:Math.max(1,ends.length)};
}
const mobileQuery='(max-width:760px)';
const subscribeMobile=fn=>{const q=window.matchMedia(mobileQuery);q.addEventListener('change',fn);return()=>q.removeEventListener('change',fn);};
const mobileSnapshot=()=>window.matchMedia(mobileQuery).matches;
function ResourceLabel({r,mode,onResource}){
  return <button type="button" className="dr-resource" onClick={()=>onResource(r.code)}>
    <strong>{r.name}</strong><span>{r.code} · {label(r,mode)}</span>
    {mode==='bay'&&r.maintenanceStatus!=='Ready'&&<em>{r.maintenanceStatus==='Broken'?'Hỏng':r.maintenanceStatus==='Maintenance'?'Bảo trì':r.maintenanceStatus}</em>}
  </button>;
}
const DesktopRows=memo(function DesktopRows({rows,mode,disabled,onDetail,onResource,prep}){
  const tech=mode==='tech';
  return <>{rows.length===0&&<p className="dr-none">{tech?'Không có kỹ thuật viên':'Không có khoang dịch vụ'} trong phạm vi này.</p>}
    {rows.map(r=><div className="dr-resource-row" key={(tech?'t:':'b:')+r.code} style={{'--dr-lanes':r.count}}>
      <ResourceLabel r={r} mode={mode} onResource={onResource}/>
      <div className="dr-lanes">{!tech&&HOURS.map(h=><button type="button" key={h} className="dr-start" disabled={disabled||r.maintenanceStatus!=='Ready'} aria-label={'Mở phiếu đặt lịch '+r.code+' lúc '+hourLabel(h)} onClick={()=>prep(r,h)} style={{left:(h-8)*10+'%'}}><span aria-hidden="true">+</span></button>)}
        {r.spans.map(({a,style,caption,tone,from})=><button type="button" className="dr-event" data-tone={tone} key={a.code} title={caption} aria-label={'Chi tiết '+caption} onClick={()=>onDetail(a.code)} style={style}>
          <strong>{a.plate||a.code}</strong><small>{from} · {a.serviceType||a.statusText}</small>
        </button>)}
      </div>
    </div>)}</>;
});
const MobileAgenda=memo(function MobileAgenda({rows,mode,hour,disabled,onDetail,onResource,prep}){
  const tech=mode==='tech';
  return <div className="dr-agenda" aria-label={'Danh sách theo giờ '+hourLabel(hour)}>
    <h3>{tech?'Kỹ thuật viên':'Khoang'} lúc {hourLabel(hour)}</h3>
    {rows.map(r=>{const items=r.spans.filter(s=>s.start<hour-7&&hour-8<s.end);return <div className="dr-agenda-row" key={r.code}>
      <ResourceLabel r={r} mode={mode} onResource={onResource}/>
      {items.length===0&&<small>Không có lịch đã gán trong khung này.</small>}
      {items.map(({a,from,to,tone})=><button className="dr-ticket" type="button" key={a.code} data-tone={tone} onClick={()=>onDetail(a.code)}><strong>{from}–{to}</strong><span>{a.plate||a.code} · {a.serviceType}</span></button>)}
      {!tech&&<button className="dr-inline" type="button" disabled={disabled||r.maintenanceStatus!=='Ready'} onClick={()=>prep(r,hour)}>Mở phiếu đặt lịch</button>}
    </div>})}
  </div>;
});

export default function DispatchTimeRail({board,date,mode,setMode,hour,setHour,disabled,onDetail,onNew,onResource}) {
  const tech=mode==='tech', refs=useRef([]);
  const mobile=useSyncExternalStore(subscribeMobile,mobileSnapshot,()=>false);
  const byMode=useMemo(()=>({bay:board.bays.map(r=>({...r,...pack(r.appointments,date)})),tech:board.engineers.map(r=>({...r,...pack(r.appointments,date)}))}),[board,date]);
  const rows=byMode[mode];
  const hm=board.hourlyMatrix.find(x=>x.hour===hourLabel(hour));
  // An older API clamps totalCap to one. No ready bays means no workshop capacity, not one.
  const hasReady=board.bays.some(b=>b.maintenanceStatus==='Ready'&&b.capacityPerSlot>0);
  const cap=hm?(hasReady?hm.capacity:0):null;
  const pressure=hm&&cap!==null?(cap===0?'Không có công suất khoang':hm.occupied>cap?'Lịch vượt công suất':hm.occupied===cap?'Lịch bằng công suất':'Dưới công suất danh nghĩa'):'Chưa có số liệu giờ này';
  function move(e,i) {
    const next=e.key==='ArrowRight'?Math.min(9,i+1):e.key==='ArrowLeft'?Math.max(0,i-1):e.key==='Home'?0:e.key==='End'?9:null;
    if(next===null)return;e.preventDefault();setHour(HOURS[next]);refs.current[next]?.focus({preventScroll:true});
  }
  const prep=useCallback((r,h)=>{if(!disabled&&r.maintenanceStatus==='Ready')onNew({bayCode:r.code,dealerCode:r.dealerCode,preferredAt:date+'T'+hourLabel(h)});},[disabled,date,onNew]);
  return <section className="dr-board" aria-label="Trục điều phối theo giờ">
    <div className="dr-board-header">
      <div><h2>Lịch trong ca</h2><span className="dr-caption">{tech?'Phân theo kỹ thuật viên':'Phân theo khoang dịch vụ'}</span></div>
      <div className="dr-switch" data-tech={tech} role="group" aria-label="Xem lịch theo">
        <i aria-hidden="true"/>{[['bay','Khoang','grid'],['tech','Kỹ thuật viên','users']].map(([v,l,ic])=><button key={v} type="button" aria-pressed={v===mode} onClick={()=>setMode(v)}><Icon name={ic} size={15}/>{l}</button>)}
      </div>
    </div>
    <div className="dr-scene">
      <div className="dr-ruler-row"><div className="dr-scale-label"><span>Khung giờ</span><small>Lịch / công suất</small></div>
        <div className="dr-ruler" role="group" aria-label="Chọn khung giờ. Dùng phím mũi tên để đổi giờ.">{HOURS.map((h,i)=>{
          const stat=board.hourlyMatrix.find(x=>x.hour===hourLabel(h)), c=stat?(hasReady?stat.capacity:0):null;
          return <button type="button" key={h} ref={x=>refs.current[i]=x} tabIndex={h===hour?0:-1} className="dr-hour" aria-pressed={h===hour} aria-label={'Xem khung '+hourLabel(h)} onKeyDown={e=>move(e,i)} onClick={()=>setHour(h)}>
            <strong>{hourLabel(h)}</strong><small>{stat?stat.occupied+'/'+c:'—'}</small><i aria-hidden="true"><b style={{width:(c>0?Math.min(100,stat.occupied*100/c):0)+'%'}}/></i>
          </button>})}</div>
      </div>
      {!mobile&&<div className="dr-rows">
        <div className="dr-guides" style={{'--dr-index':hour-8}} aria-hidden="true"><i/></div>
        <DesktopRows rows={rows} mode={mode} disabled={disabled} onDetail={onDetail} onResource={onResource} prep={prep}/>
      </div>}
    </div>
    <div className="dr-readout" role="status" aria-live="polite" aria-atomic="true">
      <span className="dr-clock"><Icon name="clock" size={19}/><strong>{hourLabel(hour)}</strong></span>
      <div><b>{hm?hm.occupied+' lịch trùng khung · '+cap+' suất khoang':pressure}</b>{hm&&<small>{pressure}. Tính cả lịch chưa phân công.</small>}</div>
    </div>
    {mobile&&<MobileAgenda rows={rows} mode={mode} hour={hour} disabled={disabled} onDetail={onDetail} onResource={onResource} prep={prep}/>}
  </section>;
}
