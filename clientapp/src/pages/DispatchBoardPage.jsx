import React, { memo, useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { api, exportTable, fmtTime } from '../api';
import SlaAutomationDrawer from '../components/SlaAutomationDrawer';
import { Icon, Modal, StatusBadge } from '../components/UiKit';
import { BookingPending } from '../components/bookingMotion.jsx';
import { useVinaPageExport, VinaSavedViewsBar } from '../vinacore-ui';

import DispatchTimeRail, {hourLabel} from './DispatchTimeRail';
import './dispatch-ruler.css';
const localDay=()=>new Date().toLocaleDateString('sv-SE');
// A generic per-tab marker, never the customer, bay, key or request body.
const BREAKDOWN_PENDING='minibooking_dispatch_unresolved';
let breakdownPending=false;
function isBreakdownHeld(){try{return breakdownPending||sessionStorage.getItem(BREAKDOWN_PENDING)==='1';}catch{return breakdownPending;}}
function setBreakdownPending(pending){breakdownPending=pending;try{if(pending)sessionStorage.setItem(BREAKDOWN_PENDING,'1');else sessionStorage.removeItem(BREAKDOWN_PENDING);}catch{/* in-memory hold while this document lives */}}
function isBreakdownReceipt(res,request){return res?.bayCode===request.bayCode.trim().toUpperCase()&&res.maintenanceStatus===request.maintenanceStatus&&Number.isSafeInteger(res.affected)&&Number.isSafeInteger(res.reassignedCount)&&res.reassignedCount>=0&&res.affected>=res.reassignedCount;}


export default function DispatchBoardPage({ onOpenNew, onOpenDetail, onOpenAction, onToast, refreshKey }) {
  const navigate = useNavigate();
  const [date, setDate] = useState(localDay);
  const [dealer, setDealer] = useState('');
  const dealerControl=useRef(null);
  const [viewMode, setViewMode] = useState('bay'); // 'bay' | 'tech'
  const [hour,setHour]=useState(8);
  const openResource=useCallback(code=>navigate('/dispatch/'+encodeURIComponent(code)+'?date='+encodeURIComponent(date)),[navigate,date]);
  const [revision,bump]=useState(0), [snapshot,setSnapshot]=useState(null);
  const [fetchState,setFetchState]=useState({key:'',state:'pending'});
  const [posting,setPosting]=useState(false), postLock=useRef(false);
  const [breakdownHeld,setBreakdownHeld]=useState(isBreakdownHeld);
  const scope=date+'|'+dealer, key=scope+'|'+refreshKey+'|'+revision;
  const board=snapshot?.scope===scope?snapshot.value:null;
  const phase=fetchState.key===key?fetchState.state:'pending', ready=!!board&&phase==='ready';
  const load=()=>bump(n=>n+1);

  const [slaOpen, setSlaOpen] = useState(false);

  const [bdOpen, setBdOpen] = useState(false);
  const [bdForm, setBdForm] = useState({ bayCode: '', maintenanceStatus: 'Broken', reason: 'Sự cố thủy lực cầu nâng cần chuyển lịch khẩn cấp' });

  useEffect(()=>{
    let current=true;
    setFetchState({key,state:'pending'});
    if(!date){setFetchState({key,state:'invalid'});return;}
    const qs=new URLSearchParams({date,...(dealer?{dealer}:{})});
    api('/api/v1/dispatch/board?'+qs,{cache:'no-store'}).then(res=>{
      if(!current)return;
      if(res?.date!==date||res?.dealerCode!==(dealer||'ALL')||!['bays','engineers','unassigned','hourlyMatrix'].every(k=>Array.isArray(res[k])))throw new Error('Phản hồi không khớp phạm vi đã chọn.');
      setSnapshot({scope,value:res}); setFetchState({key,state:'ready'});
      setBdForm(p=>res.bays.some(b=>b.code===p.bayCode)?p:{...p,bayCode:res.bays[0]?.code||''});
    }).catch(()=>{if(current)setFetchState({key,state:'error'});});
    return ()=>{current=false;};
  },[key]);
  useEffect(()=>{setBdOpen(false);},[scope]);

  const todayIso = useMemo(localDay, []);
  const savedViewFilters = useMemo(() => ({ date, dealer, viewMode }), [date, dealer, viewMode]);
  const builtInViews = useMemo(() => [
    { id: 'disp_today_bay', name: 'Hôm nay · Gantt Khoang', filters: { date: todayIso, dealer: '', viewMode: 'bay' } },
    { id: 'disp_today_tech', name: 'Hôm nay · Gantt KTV', filters: { date: todayIso, dealer: '', viewMode: 'tech' } },
    { id: 'disp_vn001', name: 'Xưởng VN001 (Cầu Giấy)', filters: { date: todayIso, dealer: 'VN001', viewMode: 'bay' } },
    { id: 'disp_vn002', name: 'Xưởng VN002 (Long Biên)', filters: { date: todayIso, dealer: 'VN002', viewMode: 'bay' } }
  ], [todayIso]);

  const applySavedView = (vf) => {
    if (vf?.date) setDate(vf.date);
    setDealer(vf?.dealer || '');
    if (['bay','tech'].includes(vf?.viewMode)) setViewMode(vf.viewMode);
  };

  const resetSavedView = () => {
    setDate(todayIso);
    setDealer('');
    setViewMode('bay');
  };

  const triggerBayBreakdown = async (e) => {
    e.preventDefault();
    if(!ready||postLock.current||isBreakdownHeld()||!board.bays.some(b=>b.code===bdForm.bayCode))return;
    const request={bayCode:bdForm.bayCode,date,maintenanceStatus:bdForm.maintenanceStatus,reason:bdForm.reason};
    postLock.current=true;setPosting(true);setBreakdownPending(true);setBreakdownHeld(true);
    try {
      const res = await api('/api/v1/dispatch/bay-breakdown', {
        method: 'POST', noReplay: true, body: request
      });
      if(!isBreakdownReceipt(res,request))throw new Error('Phản hồi không khớp thao tác đã gửi.');
      setBreakdownPending(false);setBreakdownHeld(false);
      onToast(true, `Đã khóa ${res.bayCode} (${res.maintenanceStatus}): Tự động chuyển ${res.reassignedCount}/${res.affected} lịch sang khoang khác.`);
      setBdOpen(false);
      load();
    } catch (err) {
      if(err.httpStatus===401||err.httpStatus===403){
        setBreakdownPending(false);setBreakdownHeld(false);
        if(err.message!=='AUTH_REQUIRED')onToast(false,err.message);
      }else{
        // A refresh of the board is not proof of the original write outcome.
        setBdOpen(false);load();
        onToast(false,'Chưa xác định kết quả xử lý sự cố. Không gửi lại; kiểm tra lịch và liên hệ người quản lý để đối soát.');
      }
    } finally {postLock.current=false;setPosting(false);}
  };

  useVinaPageExport(
    ready ? {
      title: `Điều phối Khoang dịch vụ & KTV (${date})`,
      onExportExcel: () =>
        exportTable(
          'xlsx',
          `Điều phối Khoang dịch vụ & KTV (${date})`,
          ['Mã khoang', 'Tên khoang', 'Loại khoang', 'Công suất/slot', 'Số xe', 'Phút đặt', 'Tỷ lệ lấp đầy (%)'],
          (board?.bays || []).map((b) => [b.code, b.name, b.bayType, b.capacityPerSlot, b.bookedCount, b.bookedMinutes, b.utilizationPct]),
          `minibooking-dieu-phoi-khoang-${date}`
        ),
      onExportPdf: () =>
        exportTable(
          'pdf',
          `Điều phối Khoang dịch vụ & KTV (${date})`,
          ['Mã khoang', 'Tên khoang', 'Loại khoang', 'Công suất/slot', 'Số xe', 'Phút đặt', 'Tỷ lệ lấp đầy (%)'],
          (board?.bays || []).map((b) => [b.code, b.name, b.bayType, b.capacityPerSlot, b.bookedCount, b.bookedMinutes, b.utilizationPct]),
          `minibooking-dieu-phoi-khoang-${date}`
        )
    } : null,
    [board, date,ready]
  );

  return (
    <div className="dispatch-ruler">
      <header className="dr-mast">
        <div className="dr-identity"><span className="dr-symbol" aria-hidden="true"><svg viewBox="0 0 36 36" fill="none" stroke="currentColor" strokeWidth="2"><path d="M5 6v24M5 10h22m-18 6h9m3 0h10M5 22h19m-11 5h17"/></svg></span><div><div className="dr-caption">MiniBooking · Vận hành</div><h1>Điều phối xưởng</h1></div></div>
        <div className="dr-actions"><details className="dr-action-menu"><summary>Tác vụ xưởng</summary><div className="dr-action-list"><button className="dr-command" type="button" onClick={()=>setSlaOpen(true)}><Icon name="bell"/>SLA &amp; tự động hóa</button><button className="dr-command dr-break" type="button" disabled={!ready||breakdownHeld||!board?.bays.length} onClick={()=>setBdOpen(true)}><Icon name="wrench"/>Sự cố khoang</button></div></details><button className="dr-primary" type="button" disabled={!ready} onClick={()=>{if(!ready)return;if(!dealer){dealerControl.current?.focus();return;}onOpenNew({dealerCode:dealer,preferredAt:date+'T'+hourLabel(hour)});}}><Icon name="plus"/>{dealer?'Đặt lịch mới':'Chọn xưởng để đặt lịch'}</button></div>
      </header>
      <div className="dr-tools">
        <label>Ngày làm việc<input aria-label="Ngày làm việc" type="date" value={date} onChange={e=>setDate(e.target.value)}/></label>
        <label>Chi nhánh<select ref={dealerControl} aria-label="Chi nhánh" value={dealer} onChange={e=>setDealer(e.target.value)}><option value="">Tất cả chi nhánh</option><option value="VN001">VN001 · Cầu Giấy</option><option value="VN002">VN002 · Long Biên</option><option value="VN003">VN003 · Quận 7</option></select></label>
        <details className="dr-views"><summary>Chế độ xem đã lưu</summary><VinaSavedViewsBar appCode="minibooking" screenKey="dispatch_board" apiBaseUrl="/api/v1/saved-views" currentFilters={savedViewFilters} defaultViews={builtInViews} onApplyView={applySavedView} onResetFilters={resetSavedView}/></details>
      </div>
      {phase!=='ready'&&<div className="dr-state" role="status">{phase==='pending'?<BookingPending compact announce={false} label={board?'Đang cập nhật. Tạm khóa thao tác trên số liệu cũ.':'Đang tải lịch xưởng…'}/>:<><Icon name="bell"/><span>{phase==='invalid'?'Chọn ngày làm việc.':'Chưa tải được bảng điều phối.'}{phase==='error'&&board?' Bảng dưới là số liệu lần trước.':''}</span></>}{phase==='error'&&<button type="button" onClick={load}>Thử lại</button>}</div>}
      {breakdownHeld&&!posting&&<div className="dr-state" role="status"><Icon name="bell"/><span>Chưa xác định kết quả xử lý sự cố. Tạm khóa gửi lại trong tab này; bảng cập nhật chỉ để đối soát.</span><button type="button" onClick={load}>Kiểm tra bảng</button></div>}
      {board&&<><DispatchTimeRail board={board} date={date} mode={viewMode} setMode={setViewMode} hour={hour} setHour={setHour} disabled={!ready} onDetail={onOpenDetail} onNew={onOpenNew} onResource={openResource}/>
      <DispatchLowerTables board={board} date={date} ready={ready} onResource={openResource} onOpenAction={onOpenAction}/>

      </>}
      {bdOpen && ready && (
        <Modal title="Xử lý Sự cố Khoang & Tự động Điều chuyển Lịch" onClose={() => setBdOpen(false)} footer={<><button type="button" className="btn ghost" onClick={() => setBdOpen(false)}>Đóng</button><button type="submit" form="bdForm" className="btn danger" disabled={!ready||posting||breakdownHeld||!bdForm.bayCode}>Khóa Khoang &amp; Chuyển lịch</button></>}>
          <form id="bdForm" onSubmit={triggerBayBreakdown} className="form-grid">
            <div>
              <label htmlFor="dr-broken">Khoang gặp sự cố *</label>
              <select id="dr-broken" value={bdForm.bayCode} onChange={(e) => setBdForm({ ...bdForm, bayCode: e.target.value })}>
                {(board?.bays || []).length === 0 && <option value="">-- Chưa có khoang --</option>}
                {(board?.bays || []).map((b) => <option key={b.code} value={b.code}>{b.code} — {b.name} ({b.bookedCount} xe)</option>)}
              </select>
            </div>
            <div>
              <label htmlFor="dr-maintenance">Trạng thái mới</label>
              <select id="dr-maintenance" value={bdForm.maintenanceStatus} onChange={(e) => setBdForm({ ...bdForm, maintenanceStatus: e.target.value })}>
                <option value="Broken">Broken (Hỏng đột xuất)</option>
                <option value="Maintenance">Maintenance (Bảo trì cầu nâng)</option>
              </select>
            </div>
            <div style={{ gridColumn: '1 / -1' }}><label htmlFor="dr-reason">Lý do sự cố *</label><input id="dr-reason" required value={bdForm.reason} onChange={(e) => setBdForm({ ...bdForm, reason: e.target.value })} /></div>
          </form>
        </Modal>
      )}

      <SlaAutomationDrawer
        open={slaOpen}
        onClose={() => setSlaOpen(false)}
        onToast={onToast}
        onOpenDetail={onOpenDetail}
      />
    </div>
  );
}

const DispatchLowerTables=memo(function DispatchLowerTables({board,date,ready,onResource,onOpenAction}){
  return (
    <div className="dr-lower">
        <div className="card">
          <div className="card-header">
            <h3 className="card-title">Điều phối Kỹ thuật viên &amp; Tải công việc ({date})</h3>
            <span className="muted">{board?.engineers?.length || 0} KTV trực</span>
          </div>
          <div className="table-wrap" data-no-row-detail="true">
            <table>
              <thead><tr><th>KTV / Tổ</th><th>Kỹ năng</th><th>Ca trực</th><th>Số ca</th><th>Phút giao / Định mức</th><th>Tải (%)</th><th>Chi tiết</th></tr></thead>
              <tbody>
                {(board?.engineers || []).map((e) => {
                  const openTech = () => onResource(e.code);
                  return (
                    <tr key={e.code} data-no-row-detail="true" onClick={openTech} style={{ cursor: 'pointer' }}>
                      <td><div><strong>{e.name}</strong></div><div className="muted mono">{e.code} · {e.defaultBayCode || '—'}</div></td>
                      <td><div>{e.skill}</div><span className="badge info">{e.skillLevel}</span></td>
                      <td className="tnum">{e.shiftTime}</td>
                      <td className="tnum"><strong>{e.jobs}</strong></td>
                      <td className="tnum">{e.assignedMinutes} / {e.dailyStdMinutes}p</td>
                      <td><span className={`badge ${e.allocationPct >= 90 ? 'danger' : e.allocationPct >= 60 ? 'warning' : 'success'}`}>{e.allocationPct}%</span></td>
                      <td onClick={(ev) => ev.stopPropagation()}>
                        <button type="button" className="btn xs ghost" onClick={openTech}>Chi tiết →</button>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        </div>

        <div className="card">
          <div className="card-header">
            <h3 className="card-title">Lịch hẹn chưa gán Khoang / KTV ({board?.unassigned?.length || 0})</h3>
          </div>
          <div className="table-wrap" data-no-row-detail="true">
            <table>
              <thead><tr><th>Mã hẹn</th><th>Khách / Xe</th><th>Dịch vụ</th><th>Giờ hẹn</th><th>Trạng thái</th><th>Điều phối</th></tr></thead>
              <tbody>
                {(board?.unassigned || []).length === 0 && <tr><td colSpan={6} className="muted">Tất cả lịch ngày {date} đã được phân khoang &amp; KTV.</td></tr>}
                {(board?.unassigned || []).map((a) => {
                  const openApptDispatch = () => onResource(a.code);
                  return (
                    <tr key={a.code} data-no-row-detail="true" onClick={openApptDispatch} style={{ cursor: 'pointer' }}>
                      <td className="mono"><strong>{a.code}</strong></td>
                      <td><div>{a.customerName}</div><div className="muted mono">{a.plate || a.phone}</div></td>
                      <td>{a.serviceType}</td>
                      <td className="tnum">{fmtTime(a.preferredAt)}</td>
                      <td><StatusBadge status={a.status} /></td>
                      <td onClick={(ev) => ev.stopPropagation()}>
                        <div style={{ display: 'flex', gap: 4, flexWrap: 'wrap' }}>
                          <button type="button" className="btn xs ghost" onClick={openApptDispatch}>Chi tiết →</button>
                          <button type="button" className="btn xs info" disabled={!ready} onClick={() => ready && onOpenAction(a, a.status === 'Requested' ? 'confirm' : 'assign')}>{a.status === 'Requested' ? 'Xác nhận lịch' : 'Gán khoang / KTV'}</button>
                        </div>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        </div>
      </div>
  );
});
