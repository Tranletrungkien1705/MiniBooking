import React, { useEffect, useMemo, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { api, exportTable, fmtTime } from '../api';
import SlaAutomationDrawer from '../components/SlaAutomationDrawer';
import { Icon, Modal, StatusBadge } from '../components/UiKit';
import { useVinaPageExport, VinaSavedViewsBar } from '../vinacore-ui';

const HOURS = [8, 9, 10, 11, 12, 13, 14, 15, 16, 17];

export default function DispatchBoardPage({ onOpenNew, onOpenDetail, onOpenAction, onToast, refreshKey }) {
  const navigate = useNavigate();
  const [date, setDate] = useState(() => new Date().toISOString().slice(0, 10));
  const [dealer, setDealer] = useState('');
  const [viewMode, setViewMode] = useState('bay'); // 'bay' | 'tech'
  const [board, setBoard] = useState(null);
  const [loading, setLoading] = useState(true);
  const [slaOpen, setSlaOpen] = useState(false);

  const [bdOpen, setBdOpen] = useState(false);
  const [bdForm, setBdForm] = useState({ bayCode: '', maintenanceStatus: 'Broken', reason: 'Sự cố thủy lực cầu nâng cần chuyển lịch khẩn cấp' });

  const load = async () => {
    setLoading(true);
    try {
      const qs = new URLSearchParams({ date, ...(dealer ? { dealer } : {}) });
      const res = await api(`/api/v1/dispatch/board?${qs}`);
      setBoard(res);
      setBdForm((p) => (
        res?.bays?.some((b) => b.code === p.bayCode)
          ? p
          : { ...p, bayCode: res?.bays?.[0]?.code || '' }
      ));
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') onToast(false, e.message);
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => { load(); }, [date, dealer, refreshKey]);

  const todayIso = useMemo(() => new Date().toISOString().slice(0, 10), []);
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
    if (vf?.viewMode) setViewMode(vf.viewMode);
  };

  const resetSavedView = () => {
    setDate(todayIso);
    setDealer('');
    setViewMode('bay');
  };

  const apptStyleClass = (st) => {
    if (st === 'Done' || st === 'ReadyForPickup') return 'ok';
    if (st === 'Requested' || st === 'QualityCheck') return 'warn';
    if (st === 'AssignedBayAndTech') return 'purple';
    if (st === 'InService' || st === 'CheckedIn') return 'info';
    return '';
  };

  const overlapsHour = (appt, h) => {
    const start = new Date(appt.preferredAt);
    const end = new Date(appt.plannedEndAt);
    const slotStart = new Date(date + 'T00:00:00');
    slotStart.setHours(h, 0, 0, 0);
    const slotEnd = new Date(slotStart.getTime() + 3600000);
    return start < slotEnd && slotStart < end;
  };

  const triggerBayBreakdown = async (e) => {
    e.preventDefault();
    try {
      const res = await api('/api/v1/dispatch/bay-breakdown', {
        method: 'POST',
        body: { bayCode: bdForm.bayCode, date, maintenanceStatus: bdForm.maintenanceStatus, reason: bdForm.reason }
      });
      onToast(true, `Đã khóa ${res.bayCode} (${res.maintenanceStatus}): Tự động chuyển ${res.reassignedCount}/${res.affected} lịch sang khoang khác.`);
      setBdOpen(false);
      load();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast(false, err.message);
    }
  };

  useVinaPageExport(
    {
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
    },
    [board, date]
  );

  return (
    <div>
      <div className="card">
        <div className="card-header">
          <div>
            <h3 className="card-title">Bảng điều phối Khoang dịch vụ &amp; Công suất Kỹ thuật viên (Gantt)</h3>
            <div className="muted">Kiểm tra trùng lịch theo khoảng thời gian thực tế [Bắt đầu, Kết thúc) · Chuyển đổi Gantt Khoang / Gantt KTV</div>
          </div>
          <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', alignItems: 'center' }}>
            <div style={{ display: 'inline-flex', border: '1px solid var(--border)', borderRadius: 8, overflow: 'hidden' }}>
              <button type="button" className={`btn sm ${viewMode === 'bay' ? '' : 'ghost'}`} style={{ borderRadius: 0 }} onClick={() => setViewMode('bay')}>Gantt Khoang</button>
              <button type="button" className={`btn sm ${viewMode === 'tech' ? '' : 'ghost'}`} style={{ borderRadius: 0 }} onClick={() => setViewMode('tech')}>Gantt KTV</button>
            </div>
            <input type="date" style={{ width: 150 }} value={date} onChange={(e) => setDate(e.target.value)} />
            <select style={{ width: 165 }} value={dealer} onChange={(e) => setDealer(e.target.value)}>
              <option value="">Tất cả chi nhánh</option>
              <option value="VN001">VN001 - Cầu Giấy</option>
              <option value="VN002">VN002 - Long Biên</option>
              <option value="VN003">VN003 - Quận 7</option>
            </select>
            <button type="button" className="btn sm ghost" onClick={() => setSlaOpen(true)}>
              <Icon name="bell" size={14} /> SLA &amp; Tự động hóa
            </button>
            <button type="button" className="btn sm danger" onClick={() => setBdOpen(true)}>Sự cố Khoang</button>
            <button type="button" className="btn sm" onClick={() => onOpenNew({ preferredAt: `${date}T09:00` })}>
              <Icon name="plus" size={14} /> Đặt lịch mới
            </button>
          </div>
        </div>

        <div style={{ marginBottom: 12 }}>
          <VinaSavedViewsBar
            appCode="minibooking"
            screenKey="dispatch_board"
            apiBaseUrl="/api/v1/saved-views"
            currentFilters={savedViewFilters}
            defaultViews={builtInViews}
            onApplyView={applySavedView}
            onResetFilters={resetSavedView}
          />
        </div>

        {/* Hourly Capacity Strip */}
        <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(95px, 1fr))', gap: 8, marginBottom: 14 }}>
          {(board?.hourlyMatrix || []).map((hm) => (
            <div
              key={hm.hour}
              style={{
                padding: '8px 10px', borderRadius: 9, border: '1px solid var(--border)',
                background: hm.utilizationPct >= 85 ? 'var(--warn-bg)' : hm.occupied > 0 ? 'var(--brand-soft)' : '#fff'
              }}
            >
              <div style={{ fontSize: 12, fontWeight: 700 }}>{hm.hour}</div>
              <div className="tnum" style={{ fontSize: 13.5, fontWeight: 800, color: hm.available === 0 ? 'var(--err)' : 'var(--brand)' }}>
                {hm.occupied}/{hm.capacity} xe
              </div>
              <div className="muted tnum" style={{ fontSize: 11 }}>{hm.utilizationPct}% tải</div>
            </div>
          ))}
        </div>

        {/* Bay or Tech Gantt Matrix */}
        {loading && <div className="muted">Đang tải bảng điều phối...</div>}
        {!loading && board && viewMode === 'bay' && (
          <div className="gantt-wrap">
            <div className="gantt-grid">
              <div className="gantt-head">Khoang dịch vụ / Cầu nâng</div>
              {HOURS.map((h) => <div key={h} className="gantt-head">{String(h).padStart(2, '0')}:00</div>)}

              {board.bays.map((b) => (
                <React.Fragment key={b.code}>
                  <div
                    className="gantt-bay-cell"
                    style={{ cursor: 'pointer' }}
                    title={`Mở chi tiết điều phối khoang ${b.code}`}
                    onClick={() => navigate(`/dispatch/${encodeURIComponent(b.code)}?date=${encodeURIComponent(date)}`)}
                  >
                    <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                      <strong className="mono" style={{ color: 'var(--brand)' }}>{b.code} →</strong>
                      <span className={`badge ${b.maintenanceStatus !== 'Ready' ? 'danger' : b.utilizationPct >= 80 ? 'warning' : 'primary'}`}>
                        {b.maintenanceStatus !== 'Ready' ? b.maintenanceStatus : `${b.utilizationPct}%`}
                      </span>
                    </div>
                    <div style={{ fontSize: 12, fontWeight: 600 }}>{b.name}</div>
                    <div className="muted" style={{ fontSize: 11 }}>{b.bayType} · Cap: {b.capacityPerSlot}</div>
                  </div>

                  {HOURS.map((h) => {
                    const cellAppts = (b.appointments || []).filter((a) => overlapsHour(a, h));
                    return (
                      <div
                        key={h}
                        className="gantt-slot-cell"
                        title={`Nhấn để đặt lịch vào ${b.code} lúc ${String(h).padStart(2, '0')}:00`}
                        onClick={() => onOpenNew({ bayCode: b.code, dealerCode: b.dealerCode, preferredAt: `${date}T${String(h).padStart(2, '0')}:00` })}
                      >
                        {cellAppts.map((a) => (
                          <div key={a.code} className={`gantt-appt ${apptStyleClass(a.status)}`} onClick={(e) => { e.stopPropagation(); onOpenDetail(a.code); }}>
                            <div style={{ fontWeight: 700 }}>{a.plate || a.code}</div>
                            <div>{a.customerName}</div>
                            <div className="muted" style={{ fontSize: 10 }}>{fmtTime(a.preferredAt)} ({a.estimatedMinutes}p) · {a.engineer || 'Chưa KTV'}</div>
                          </div>
                        ))}
                      </div>
                    );
                  })}
                </React.Fragment>
              ))}
            </div>
          </div>
        )}

        {!loading && board && viewMode === 'tech' && (
          <div className="gantt-wrap">
            <div className="gantt-grid">
              <div className="gantt-head">Kỹ thuật viên / Ca trực</div>
              {HOURS.map((h) => <div key={h} className="gantt-head">{String(h).padStart(2, '0')}:00</div>)}

              {(board.engineers || []).map((eng) => (
                <React.Fragment key={eng.code}>
                  <div
                    className="gantt-bay-cell"
                    style={{ cursor: 'pointer' }}
                    title={`Mở chi tiết lịch KTV ${eng.name}`}
                    onClick={() => navigate(`/dispatch/${encodeURIComponent(eng.code)}?date=${encodeURIComponent(date)}`)}
                  >
                    <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                      <strong className="mono" style={{ color: 'var(--brand)' }}>{eng.code} →</strong>
                      <span className={`badge ${eng.allocationPct >= 90 ? 'danger' : eng.allocationPct >= 60 ? 'warning' : 'success'}`}>{eng.allocationPct}%</span>
                    </div>
                    <div style={{ fontSize: 12, fontWeight: 600 }}>{eng.name}</div>
                    <div className="muted" style={{ fontSize: 11 }}>{eng.skillLevel} · {eng.shiftTime}</div>
                  </div>

                  {HOURS.map((h) => {
                    const cellAppts = (eng.appointments || []).filter((a) => overlapsHour(a, h));
                    return (
                      <div key={h} className="gantt-slot-cell">
                        {cellAppts.map((a) => (
                          <div key={a.code} className={`gantt-appt ${apptStyleClass(a.status)}`} onClick={(e) => { e.stopPropagation(); onOpenDetail(a.code); }}>
                            <div style={{ fontWeight: 700 }}>{a.plate || a.code}</div>
                            <div>{a.serviceType}</div>
                            <div className="muted" style={{ fontSize: 10 }}>{fmtTime(a.preferredAt)} · Khoang {a.bayCode || '—'}</div>
                          </div>
                        ))}
                      </div>
                    );
                  })}
                </React.Fragment>
              ))}
            </div>
          </div>
        )}
      </div>

      <div className="charts-grid">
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
                  const openTech = () => navigate(`/dispatch/${encodeURIComponent(e.code)}?date=${encodeURIComponent(date)}`);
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
                  const openApptDispatch = () => navigate(`/dispatch/${encodeURIComponent(a.code)}?date=${encodeURIComponent(date)}`);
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
                          <button type="button" className="btn xs info" onClick={() => onOpenAction(a, a.status === 'Requested' ? 'confirm' : 'assign')}>Gán Khoang/KTV</button>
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

      {bdOpen && (
        <Modal title="Xử lý Sự cố Khoang & Tự động Điều chuyển Lịch" onClose={() => setBdOpen(false)} footer={<><button type="button" className="btn ghost" onClick={() => setBdOpen(false)}>Đóng</button><button type="submit" form="bdForm" className="btn danger">Khóa Khoang &amp; Chuyển lịch</button></>}>
          <form id="bdForm" onSubmit={triggerBayBreakdown} className="form-grid">
            <div>
              <label>Khoang gặp sự cố *</label>
              <select value={bdForm.bayCode} onChange={(e) => setBdForm({ ...bdForm, bayCode: e.target.value })}>
                {(board?.bays || []).length === 0 && <option value="">-- Chưa có khoang --</option>}
                {(board?.bays || []).map((b) => <option key={b.code} value={b.code}>{b.code} — {b.name} ({b.bookedCount} xe)</option>)}
              </select>
            </div>
            <div>
              <label>Trạng thái mới</label>
              <select value={bdForm.maintenanceStatus} onChange={(e) => setBdForm({ ...bdForm, maintenanceStatus: e.target.value })}>
                <option value="Broken">Broken (Hỏng đột xuất)</option>
                <option value="Maintenance">Maintenance (Bảo trì cầu nâng)</option>
              </select>
            </div>
            <div style={{ gridColumn: '1 / -1' }}><label>Lý do sự cố *</label><input required value={bdForm.reason} onChange={(e) => setBdForm({ ...bdForm, reason: e.target.value })} /></div>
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