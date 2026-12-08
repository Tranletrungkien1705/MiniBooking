import React, { useEffect, useState } from 'react';
import { api, fmtTime } from '../api';
import { Icon, StatusBadge, TableExportButtons } from '../components/UiKit';

const HOURS = [8, 9, 10, 11, 12, 13, 14, 15, 16, 17];

export default function DispatchBoardPage({ onOpenNew, onOpenDetail, onOpenAction, onToast, refreshKey }) {
  const [date, setDate] = useState(() => new Date().toISOString().slice(0, 10));
  const [dealer, setDealer] = useState('');
  const [board, setBoard] = useState(null);
  const [loading, setLoading] = useState(true);

  const load = async () => {
    setLoading(true);
    try {
      const qs = new URLSearchParams({ date, ...(dealer ? { dealer } : {}) });
      const res = await api(`/api/v1/dispatch/board?${qs}`);
      setBoard(res);
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') onToast(false, e.message);
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => { load(); }, [date, dealer, refreshKey]);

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

  return (
    <div>
      <div className="card">
        <div className="card-header">
          <div>
            <h3 className="card-title">Bảng điều phối Khoang dịch vụ &amp; Công suất Kỹ thuật viên (Dispatch Board)</h3>
            <div className="muted">Kiểm tra trùng lịch theo khoảng thời gian thực tế [Bắt đầu, Kết thúc) · Nhấn ô trống để đặt lịch ngay</div>
          </div>
          <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', alignItems: 'center' }}>
            <input type="date" style={{ width: 150 }} value={date} onChange={(e) => setDate(e.target.value)} />
            <select style={{ width: 170 }} value={dealer} onChange={(e) => setDealer(e.target.value)}>
              <option value="">Tất cả chi nhánh</option>
              <option value="VN001">VN001 - Cầu Giấy</option>
              <option value="VN002">VN002 - Long Biên</option>
              <option value="VN003">VN003 - Quận 7</option>
            </select>
            <TableExportButtons
              title={`DieuPhoiKhoang_${date}`}
              columns={['Mã khoang', 'Tên khoang', 'Loại khoang', 'Công suất/slot', 'Số xe', 'Phút đặt', 'Tỷ lệ lấp đầy (%)']}
              rows={(board?.bays || []).map((b) => [b.code, b.name, b.bayType, b.capacityPerSlot, b.bookedCount, b.bookedMinutes, b.utilizationPct])}
              onToast={onToast}
            />
            <button type="button" className="btn sm" onClick={() => onOpenNew({ preferredAt: `${date}T09:00` })}>
              <Icon name="plus" size={14} /> Đặt lịch mới
            </button>
          </div>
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

        {/* Bay Gantt Matrix */}
        {loading && <div className="muted">Đang tải bảng điều phối khoang...</div>}
        {!loading && board && (
          <div className="gantt-wrap">
            <div className="gantt-grid">
              <div className="gantt-head">Khoang dịch vụ / Cầu nâng</div>
              {HOURS.map((h) => (
                <div key={h} className="gantt-head">{String(h).padStart(2, '0')}:00</div>
              ))}

              {board.bays.map((b) => (
                <React.Fragment key={b.code}>
                  <div className="gantt-bay-cell">
                    <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                      <strong className="mono">{b.code}</strong>
                      <span className={`badge ${b.utilizationPct >= 80 ? 'warning' : 'primary'}`}>{b.utilizationPct}%</span>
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
                        onClick={() => onOpenNew({
                          bayCode: b.code,
                          dealerCode: b.dealerCode,
                          preferredAt: `${date}T${String(h).padStart(2, '0')}:00`
                        })}
                      >
                        {cellAppts.map((a) => (
                          <div
                            key={a.code}
                            className={`gantt-appt ${apptStyleClass(a.status)}`}
                            onClick={(e) => { e.stopPropagation(); onOpenDetail(a.code); }}
                          >
                            <div style={{ fontWeight: 700 }}>{a.plate || a.code}</div>
                            <div>{a.customerName}</div>
                            <div className="muted" style={{ fontSize: 10 }}>
                              {fmtTime(a.preferredAt)} ({a.estimatedMinutes}p) · {a.engineer || 'Chưa KTV'}
                            </div>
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
        {/* Technician Dispatch & Workload */}
        <div className="card">
          <div className="card-header">
            <h3 className="card-title">Điều phối Kỹ thuật viên &amp; Tải công việc ({date})</h3>
            <span className="muted">{board?.engineers?.length || 0} KTV trực</span>
          </div>
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>KTV / Tổ</th>
                  <th>Kỹ năng</th>
                  <th>Ca trực</th>
                  <th>Số ca</th>
                  <th>Phút giao / Định mức</th>
                  <th>Tải (%)</th>
                </tr>
              </thead>
              <tbody>
                {(board?.engineers || []).map((e) => (
                  <tr key={e.code}>
                    <td>
                      <div><strong>{e.name}</strong></div>
                      <div className="muted mono">{e.code} · {e.defaultBayCode || '—'}</div>
                    </td>
                    <td>
                      <div>{e.skill}</div>
                      <span className="badge info">{e.skillLevel}</span>
                    </td>
                    <td className="tnum">{e.shiftTime}</td>
                    <td className="tnum"><strong>{e.jobs}</strong></td>
                    <td className="tnum">{e.assignedMinutes} / {e.dailyStdMinutes}p</td>
                    <td>
                      <span className={`badge ${e.allocationPct >= 90 ? 'danger' : e.allocationPct >= 60 ? 'warning' : 'success'}`}>
                        {e.allocationPct}%
                      </span>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>

        {/* Unassigned Queue */}
        <div className="card">
          <div className="card-header">
            <h3 className="card-title">Lịch hẹn chưa gán Khoang / KTV ({board?.unassigned?.length || 0})</h3>
          </div>
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Mã hẹn</th>
                  <th>Khách / Xe</th>
                  <th>Dịch vụ</th>
                  <th>Giờ hẹn</th>
                  <th>Trạng thái</th>
                  <th>Điều phối</th>
                </tr>
              </thead>
              <tbody>
                {(board?.unassigned || []).length === 0 && (
                  <tr><td colSpan={6} className="muted">Tất cả lịch ngày {date} đã được phân khoang &amp; KTV.</td></tr>
                )}
                {(board?.unassigned || []).map((a) => (
                  <tr key={a.code}>
                    <td className="mono"><strong>{a.code}</strong></td>
                    <td><div>{a.customerName}</div><div className="muted mono">{a.plate || a.phone}</div></td>
                    <td>{a.serviceType}</td>
                    <td className="tnum">{fmtTime(a.preferredAt)}</td>
                    <td><StatusBadge status={a.status} /></td>
                    <td>
                      <button
                        type="button"
                        className="btn xs info"
                        onClick={() => onOpenAction(a, a.status === 'Requested' ? 'confirm' : 'assign')}
                      >
                        Gán Khoang/KTV
                      </button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      </div>
    </div>
  );
}
