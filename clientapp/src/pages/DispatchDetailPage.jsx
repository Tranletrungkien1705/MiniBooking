import React, { useCallback, useEffect, useMemo, useState } from 'react';
import { useNavigate, useParams, useSearchParams } from 'react-router-dom';
import { api, exportTable, fmtDT, fmtTime } from '../api';
import { Icon, StatusBadge } from '../components/UiKit';
import { useVinaPageExport } from '../vinacore-ui';

const HOURS = [8, 9, 10, 11, 12, 13, 14, 15, 16, 17];

export default function DispatchDetailPage({ onOpenNew, onOpenDetail, onToast, refreshKey, onSaved }) {
  const { id } = useParams();
  const [searchParams, setSearchParams] = useSearchParams();
  const navigate = useNavigate();

  const decodedId = useMemo(() => decodeURIComponent(id || ''), [id]);
  const [date, setDate] = useState(() => searchParams.get('date') || new Date().toISOString().slice(0, 10));
  const [tab, setTab] = useState('timeline');
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);

  const [board, setBoard] = useState(null);
  const [apptDetail, setApptDetail] = useState(null);
  const [shifts, setShifts] = useState([]);
  const [advisors, setAdvisors] = useState([]);
  const [audits, setAudits] = useState([]);

  const [assignForm, setAssignForm] = useState({ appointmentCode: '', bayCode: '', engineer: '', advisorName: '' });
  const [bdForm, setBdForm] = useState({
    maintenanceStatus: 'Broken',
    reason: 'Sự cố cầu nâng / thiết bị cần chuyển lịch khẩn cấp'
  });

  const loadData = useCallback(async () => {
    setLoading(true);
    try {
      const [boardRes, shiftsRes, advRes, audRes] = await Promise.all([
        api(`/api/v1/dispatch/board?date=${encodeURIComponent(date)}`).catch(() => null),
        api(`/api/v1/masters/shifts?date=${encodeURIComponent(date)}&page=1&pageSize=50`).catch(() => ({ items: [] })),
        api('/api/v1/masters/advisors?page=1&pageSize=50').catch(() => ({ items: [] })),
        api('/api/v1/audit-logs?page=1&pageSize=50').catch(() => ({ items: [] }))
      ]);

      setBoard(boardRes);
      setShifts(shiftsRes.items || []);
      setAdvisors(advRes.items || []);
      setAudits(audRes.items || []);

      const bayHit = (boardRes?.bays || []).find((b) => String(b.code || '').toLowerCase() === decodedId.toLowerCase());
      const techHit = (boardRes?.engineers || []).find(
        (e) =>
          String(e.code || '').toLowerCase() === decodedId.toLowerCase() ||
          String(e.name || '').toLowerCase() === decodedId.toLowerCase()
      );

      if (!bayHit && !techHit) {
        const apptRes = await api(`/api/appointments/${encodeURIComponent(decodedId)}`).catch(() => null);
        setApptDetail(apptRes);
        if (apptRes) {
          const readyBay = (boardRes?.bays || []).find((b) => b.maintenanceStatus === 'Ready');
          const availEng = (boardRes?.engineers || [])[0];
          setAssignForm({
            appointmentCode: apptRes.code,
            bayCode: apptRes.bayCode || readyBay?.code || '',
            engineer: apptRes.engineer || availEng?.name || '',
            advisorName: apptRes.advisorName || ''
          });
        }
      } else {
        setApptDetail(null);
        const firstUnassigned = (boardRes?.unassigned || [])[0];
        const readyBay = (boardRes?.bays || []).find((b) => b.maintenanceStatus === 'Ready');
        const availEng = (boardRes?.engineers || [])[0];
        setAssignForm({
          appointmentCode: firstUnassigned?.code || '',
          bayCode: bayHit ? bayHit.code : (techHit?.defaultBayCode || readyBay?.code || ''),
          engineer: techHit ? techHit.name : (availEng?.name || ''),
          advisorName: ''
        });
      }
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast?.(false, err.message);
    } finally {
      setLoading(false);
    }
  }, [date, decodedId, onToast]);

  useEffect(() => {
    loadData();
  }, [loadData, refreshKey]);

  const bayEntity = useMemo(
    () => (board?.bays || []).find((b) => String(b.code || '').toLowerCase() === decodedId.toLowerCase()) || null,
    [board, decodedId]
  );

  const techEntity = useMemo(
    () =>
      (board?.engineers || []).find(
        (e) =>
          String(e.code || '').toLowerCase() === decodedId.toLowerCase() ||
          String(e.name || '').toLowerCase() === decodedId.toLowerCase()
      ) || null,
    [board, decodedId]
  );

  const mode = bayEntity ? 'bay' : techEntity ? 'tech' : apptDetail ? 'appointment' : 'notfound';

  const entityAppointments = useMemo(() => {
    if (bayEntity) return bayEntity.appointments || [];
    if (techEntity) return techEntity.appointments || [];
    if (apptDetail) return [apptDetail];
    return [];
  }, [bayEntity, techEntity, apptDetail]);

  const relatedBlocks = useMemo(() => {
    const blocks = board?.blocks || [];
    if (bayEntity) {
      return blocks.filter((blk) => blk.blockScope === 'Toàn xưởng' || blk.bayCode === bayEntity.code);
    }
    return blocks;
  }, [board, bayEntity]);

  const relatedAudits = useMemo(() => {
    if (apptDetail) return apptDetail.auditLogs || [];
    const apptCodes = new Set(entityAppointments.map((a) => a.code));
    const keyUpper = decodedId.toUpperCase();
    const techNameLower = (techEntity?.name || '').toLowerCase();
    return (audits || []).filter(
      (l) =>
        apptCodes.has(l.entityCode) ||
        String(l.detail || '').toUpperCase().includes(keyUpper) ||
        (techNameLower && String(l.detail || '').toLowerCase().includes(techNameLower))
    );
  }, [apptDetail, entityAppointments, audits, decodedId, techEntity]);

  const techShifts = useMemo(() => {
    if (!techEntity) return shifts;
    return shifts.filter((s) => s.engineerCode === techEntity.code || s.engineerName === techEntity.name);
  }, [shifts, techEntity]);

  const overlapsHour = useCallback(
    (appt, h) => {
      if (!appt?.preferredAt) return false;
      const start = new Date(appt.preferredAt);
      const end = appt.plannedEndAt
        ? new Date(appt.plannedEndAt)
        : new Date(start.getTime() + Number(appt.estimatedMinutes || 60) * 60000);
      const slotStart = new Date(`${date}T00:00:00`);
      slotStart.setHours(h, 0, 0, 0);
      const slotEnd = new Date(slotStart.getTime() + 3600000);
      return start < slotEnd && slotStart < end;
    },
    [date]
  );

  useVinaPageExport(
    mode !== 'notfound'
      ? {
          title: `Chi tiết Điều phối ${decodedId} (${date})`,
          onExportExcel: () =>
            exportTable(
              'xlsx',
              `Chi tiết Điều phối ${decodedId} (${date})`,
              ['Mã lịch', 'Khách hàng', 'Biển số', 'Dịch vụ', 'Giờ bắt đầu', 'Thời lượng (p)', 'Khoang', 'KTV', 'Trạng thái'],
              entityAppointments.map((a) => [
                a.code, a.customerName, a.plate || '', a.serviceType, fmtDT(a.preferredAt),
                a.estimatedMinutes || 60, a.bayCode || bayEntity?.code || '', a.engineer || techEntity?.name || '', a.statusText || a.status
              ]),
              `dieu-phoi-${decodedId}-${date}`
            ),
          onExportPdf: () =>
            exportTable(
              'pdf',
              `Chi tiết Điều phối ${decodedId} (${date})`,
              ['Mã lịch', 'Khách hàng', 'Biển số', 'Dịch vụ', 'Giờ bắt đầu', 'Thời lượng (p)', 'Khoang', 'KTV', 'Trạng thái'],
              entityAppointments.map((a) => [
                a.code, a.customerName, a.plate || '', a.serviceType, fmtDT(a.preferredAt),
                a.estimatedMinutes || 60, a.bayCode || bayEntity?.code || '', a.engineer || techEntity?.name || '', a.statusText || a.status
              ]),
              `dieu-phoi-${decodedId}-${date}`
            )
        }
      : null,
    [mode, decodedId, date, entityAppointments, bayEntity, techEntity]
  );

  const onDateChange = (nextDate) => {
    setDate(nextDate);
    setSearchParams({ date: nextDate }, { replace: true });
  };

  const handleAssignSubmit = async (e) => {
    e.preventDefault();
    const targetCode = mode === 'appointment' ? apptDetail?.code : assignForm.appointmentCode;
    if (!targetCode) {
      onToast?.(false, 'Vui lòng chọn một lịch hẹn cần điều phối.');
      return;
    }
    if (!assignForm.bayCode || !assignForm.engineer) {
      onToast?.(false, 'Vui lòng chọn cả Khoang dịch vụ và Kỹ thuật viên.');
      return;
    }

    setSaving(true);
    try {
      const targetAppt =
        mode === 'appointment'
          ? apptDetail
          : (board?.unassigned || []).find((a) => a.code === targetCode);

      if (targetAppt?.status === 'Requested') {
        await api(`/api/appointments/${encodeURIComponent(targetCode)}/confirm`, {
          method: 'POST',
          body: {
            bayCode: assignForm.bayCode,
            engineer: assignForm.engineer,
            advisorName: assignForm.advisorName || null
          }
        });
      } else {
        await api(`/api/appointments/${encodeURIComponent(targetCode)}/assign`, {
          method: 'POST',
          body: {
            bayCode: assignForm.bayCode,
            engineer: assignForm.engineer,
            advisorName: assignForm.advisorName || null
          }
        });
      }
      onToast?.(true, `Đã điều phối ${targetCode} → Khoang ${assignForm.bayCode} / KTV ${assignForm.engineer}`);
      await loadData();
      onSaved?.();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast?.(false, err.message);
    } finally {
      setSaving(false);
    }
  };

  const handleBayBreakdown = async (e) => {
    e.preventDefault();
    if (!bayEntity) return;
    setSaving(true);
    try {
      const res = await api('/api/v1/dispatch/bay-breakdown', {
        method: 'POST',
        body: {
          bayCode: bayEntity.code,
          date,
          maintenanceStatus: bdForm.maintenanceStatus,
          reason: bdForm.reason
        }
      });
      onToast?.(true, `Đã khóa ${res.bayCode} (${res.maintenanceStatus}): Tự động chuyển ${res.reassignedCount}/${res.affected} lịch sang khoang khác.`);
      await loadData();
      onSaved?.();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast?.(false, err.message);
    } finally {
      setSaving(false);
    }
  };

  const handleStartService = async (code) => {
    setSaving(true);
    try {
      await api(`/api/appointments/${encodeURIComponent(code)}/start-service`, { method: 'POST', body: {} });
      onToast?.(true, `Đã đưa xe ${code} vào khoang sửa chữa`);
      await loadData();
      onSaved?.();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast?.(false, err.message);
    } finally {
      setSaving(false);
    }
  };

  if (loading && !board && !apptDetail) {
    return (
      <div className="mb-fp-page" data-no-row-detail="true">
        <div className="card"><div className="muted">Đang tải chi tiết Điều phối {decodedId}...</div></div>
      </div>
    );
  }

  if (mode === 'notfound') {
    return (
      <div className="mb-fp-page" data-no-row-detail="true">
        <div className="card">
          <h3 style={{ marginTop: 0 }}>Không tìm thấy đối tượng điều phối {decodedId}</h3>
          <p className="muted">Mã khoang, kỹ thuật viên hoặc lịch hẹn không tồn tại cho ngày {date}.</p>
          <button type="button" className="btn sm ghost" onClick={() => navigate('/dispatch')}>
            ← Quay lại Bảng Điều phối Gantt
          </button>
        </div>
      </div>
    );
  }

  return (
    <div className="mb-fp-page" data-no-row-detail="true">
      <div className="card">
        <div className="mb-fp-head-top">
          <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
            <button type="button" className="btn sm ghost" onClick={() => navigate('/dispatch')}>
              ← Bảng Điều phối Gantt
            </button>
            <span className="badge primary">
              {mode === 'bay' ? 'Khoang dịch vụ' : mode === 'tech' ? 'Kỹ thuật viên' : 'Điều phối Lịch hẹn'}
            </span>
            <span className="badge info mono">{decodedId}</span>
            {mode === 'bay' && (
              <span className={`badge ${bayEntity.maintenanceStatus === 'Ready' ? 'success' : 'danger'}`}>
                {bayEntity.maintenanceStatus}
              </span>
            )}
            {mode === 'tech' && (
              <span className={`badge ${techEntity.allocationPct >= 90 ? 'danger' : techEntity.allocationPct >= 60 ? 'warning' : 'success'}`}>
                Tải {techEntity.allocationPct}%
              </span>
            )}
            {mode === 'appointment' && <StatusBadge status={apptDetail.status} />}
          </div>
          <div style={{ display: 'flex', gap: 8, alignItems: 'center', flexWrap: 'wrap' }}>
            <input
              type="date"
              style={{ width: 150 }}
              value={date}
              onChange={(e) => onDateChange(e.target.value)}
            />
            {mode === 'appointment' && (
              <button
                type="button"
                className="btn sm ghost"
                onClick={() => (onOpenDetail ? onOpenDetail(apptDetail.code) : navigate(`/appointments/${encodeURIComponent(apptDetail.code)}`))}
              >
                Mở Hồ sơ Lịch hẹn đầy đủ →
              </button>
            )}
            <button
              type="button"
              className="btn sm"
              onClick={() =>
                onOpenNew?.({
                  bayCode: bayEntity?.code || '',
                  dealerCode: bayEntity?.dealerCode || apptDetail?.dealerCode || 'VN001',
                  preferredAt: `${date}T09:00`
                })
              }
            >
              <Icon name="plus" size={14} /> Đặt lịch mới
            </button>
          </div>
        </div>

        <h2 style={{ margin: '10px 0 4px', fontSize: 21 }}>
          {mode === 'bay' && `${bayEntity.code} — ${bayEntity.name}`}
          {mode === 'tech' && `${techEntity.name} (${techEntity.code})`}
          {mode === 'appointment' && `${apptDetail.code} — ${apptDetail.customerName} (${apptDetail.plate || 'Chưa biển số'})`}
        </h2>
        <div className="muted">
          {mode === 'bay' && `Loại khoang: ${bayEntity.bayType} · Nhóm: ${bayEntity.bayGroup} · Chi nhánh: ${bayEntity.dealerCode} · Công suất: ${bayEntity.capacityPerSlot} xe/slot${bayEntity.evHighVoltageReady ? ' · Hỗ trợ EV cao áp' : ''}`}
          {mode === 'tech' && `Kỹ năng: ${techEntity.skill || 'Đa năng'} (${techEntity.skillLevel}) · Tổ: ${techEntity.teamCode} · Ca trực: ${techEntity.shiftTime} (${techEntity.shiftStatus}) · Khoang mặc định: ${techEntity.defaultBayCode || '—'}`}
          {mode === 'appointment' && `Dịch vụ: ${apptDetail.serviceType} (${apptDetail.estimatedMinutes}p) · Hẹn lúc: ${fmtDT(apptDetail.preferredAt)} · Khoang: ${apptDetail.bayCode || 'Chưa gán'} · KTV: ${apptDetail.engineer || 'Chưa gán'}`}
        </div>
      </div>

      <div className="mb-fp-kpis">
        {mode === 'bay' && (
          <>
            <div className="mb-fp-kpi">
              <span className="muted">Tỷ lệ lấp đầy khoang ({date})</span>
              <strong className="tnum" style={{ fontSize: 18 }}>{bayEntity.utilizationPct}%</strong>
              <span className="muted">{bayEntity.bookedMinutes} / 540 phút công suất</span>
            </div>
            <div className="mb-fp-kpi">
              <span className="muted">Số xe đã phân bổ</span>
              <strong className="tnum" style={{ fontSize: 18 }}>{bayEntity.bookedCount} xe</strong>
              <span className="muted">Công suất đồng thời: {bayEntity.capacityPerSlot} xe/slot</span>
            </div>
            <div className="mb-fp-kpi">
              <span className="muted">Trạng thái Cầu nâng</span>
              <strong style={{ fontSize: 18 }}>{bayEntity.maintenanceStatus}</strong>
              <span className="muted">{bayEntity.evHighVoltageReady ? 'Đạt chuẩn EV Cao áp' : 'Khoang tiêu chuẩn'}</span>
            </div>
            <div className="mb-fp-kpi">
              <span className="muted">Hàng chờ chưa phân khoang</span>
              <strong className="tnum" style={{ fontSize: 18 }}>{(board?.unassigned || []).length} lịch</strong>
              <span className="muted">Sẵn sàng gán vào {bayEntity.code}</span>
            </div>
          </>
        )}

        {mode === 'tech' && (
          <>
            <div className="mb-fp-kpi">
              <span className="muted">Tải công việc ({date})</span>
              <strong className="tnum" style={{ fontSize: 18 }}>{techEntity.allocationPct}%</strong>
              <span className="muted">{techEntity.assignedMinutes} / {techEntity.dailyStdMinutes} phút định mức</span>
            </div>
            <div className="mb-fp-kpi">
              <span className="muted">Số ca được giao</span>
              <strong className="tnum" style={{ fontSize: 18 }}>{techEntity.jobs} xe</strong>
              <span className="muted">Hiệu suất chuẩn: {Math.round(Number(techEntity.efficiencyRate || 1) * 100)}%</span>
            </div>
            <div className="mb-fp-kpi">
              <span className="muted">Ca trực &amp; Khoang chính</span>
              <strong className="tnum" style={{ fontSize: 18 }}>{techEntity.shiftTime}</strong>
              <span className="muted">{techEntity.shiftStatus} · {techEntity.defaultBayCode || 'Linh hoạt'}</span>
            </div>
            <div className="mb-fp-kpi">
              <span className="muted">Lịch chờ phân KTV</span>
              <strong className="tnum" style={{ fontSize: 18 }}>{(board?.unassigned || []).length} lịch</strong>
              <span className="muted">Tổ {techEntity.teamCode} · {techEntity.skillLevel}</span>
            </div>
          </>
        )}

        {mode === 'appointment' && (
          <>
            <div className="mb-fp-kpi">
              <span className="muted">Thời gian hẹn &amp; Thời lượng</span>
              <strong className="tnum" style={{ fontSize: 18 }}>{fmtTime(apptDetail.preferredAt)} ({apptDetail.estimatedMinutes}p)</strong>
              <span className="muted">Xong dự kiến: {fmtTime(apptDetail.plannedEndAt)}</span>
            </div>
            <div className="mb-fp-kpi">
              <span className="muted">Khoang hiện tại</span>
              <strong className="mono" style={{ fontSize: 18 }}>{apptDetail.bayCode || 'Chưa gán'}</strong>
              <span className="muted">Chi nhánh {apptDetail.dealerCode}</span>
            </div>
            <div className="mb-fp-kpi">
              <span className="muted">Kỹ thuật viên phụ trách</span>
              <strong style={{ fontSize: 18 }}>{apptDetail.engineer || 'Chưa gán'}</strong>
              <span className="muted">CVDV: {apptDetail.advisorName || '—'}</span>
            </div>
            <div className="mb-fp-kpi">
              <span className="muted">Khoang sẵn sàng hôm nay</span>
              <strong className="tnum" style={{ fontSize: 18 }}>
                {(board?.bays || []).filter((b) => b.maintenanceStatus === 'Ready').length}/{(board?.bays || []).length}
              </strong>
              <span className="muted">RO: {apptDetail.roNo || 'Chưa Check-in'}</span>
            </div>
          </>
        )}
      </div>

      <div className="mb-fp-tabs">
        {[
          { k: 'timeline', l: `1. Timeline Khung giờ (${date})` },
          { k: 'assign', l: mode === 'appointment' ? '2. Phân bổ Khoang & KTV' : `2. Gán Lịch chưa phân bổ (${(board?.unassigned || []).length})` },
          { k: 'history', l: `3. Lịch sử Điều phối & Ca trực (${relatedAudits.length})` }
        ].map((t) => (
          <button key={t.k} type="button" className={`mb-fp-tab ${tab === t.k ? 'active' : ''}`} onClick={() => setTab(t.k)}>
            {t.l}
          </button>
        ))}
      </div>

      {tab === 'timeline' && (
        <div style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
          <div className="card">
            <h3 className="card-title" style={{ marginBottom: 12 }}>
              Lịch trình Chi tiết theo Khung giờ 08:00 – 17:00 ({date})
            </h3>
            <div className="table-wrap" data-no-row-detail="true">
              <table>
                <thead>
                  <tr>
                    <th style={{ width: 95 }}>Khung giờ</th>
                    <th>Lịch hẹn đang xếp</th>
                    <th>Khách hàng / Biển số</th>
                    <th>Dịch vụ &amp; Thời lượng</th>
                    <th>Khoang / KTV</th>
                    <th>Trạng thái</th>
                    <th>Thao tác</th>
                  </tr>
                </thead>
                <tbody>
                  {HOURS.map((h) => {
                    const slotLabel = `${String(h).padStart(2, '0')}:00`;
                    const slotAppts = entityAppointments.filter((a) => overlapsHour(a, h));
                    if (slotAppts.length === 0) {
                      return (
                        <tr key={h} data-no-row-detail="true">
                          <td className="mono"><strong>{slotLabel}</strong></td>
                          <td colSpan={5} className="muted">Khung giờ trống — sẵn sàng tiếp nhận xe</td>
                          <td>
                            <button
                              type="button"
                              className="btn xs ghost"
                              onClick={() =>
                                onOpenNew?.({
                                  bayCode: bayEntity?.code || '',
                                  dealerCode: bayEntity?.dealerCode || 'VN001',
                                  preferredAt: `${date}T${slotLabel}`
                                })
                              }
                            >
                              + Đặt slot
                            </button>
                          </td>
                        </tr>
                      );
                    }
                    return slotAppts.map((a, idx) => (
                      <tr
                        key={`${h}-${a.code}-${idx}`}
                        data-no-row-detail="true"
                        onClick={() => (onOpenDetail ? onOpenDetail(a.code) : navigate(`/appointments/${encodeURIComponent(a.code)}`))}
                        style={{ cursor: 'pointer', background: '#f0fdf4' }}
                      >
                        <td className="mono"><strong>{idx === 0 ? slotLabel : '↳'}</strong></td>
                        <td className="mono"><strong>{a.code}</strong></td>
                        <td><strong>{a.customerName}</strong><div className="muted mono">{a.plate || a.phone || '—'}</div></td>
                        <td>{a.serviceType}<div className="muted tnum">{fmtTime(a.preferredAt)} · {a.estimatedMinutes || 60}p</div></td>
                        <td><div><strong>{a.bayCode || bayEntity?.code || '—'}</strong></div><div className="muted">{a.engineer || techEntity?.name || 'Chưa gán'}</div></td>
                        <td><StatusBadge status={a.status} /></td>
                        <td onClick={(e) => e.stopPropagation()}>
                          <div style={{ display: 'flex', gap: 4, flexWrap: 'wrap' }}>
                            <button
                              type="button"
                              className="btn xs ghost"
                              onClick={() => (onOpenDetail ? onOpenDetail(a.code) : navigate(`/appointments/${encodeURIComponent(a.code)}`))}
                            >
                              Hồ sơ →
                            </button>
                            {(a.status === 'AssignedBayAndTech' || a.status === 'CheckedIn') && (
                              <button type="button" className="btn xs" disabled={saving} onClick={() => handleStartService(a.code)}>
                                Vào khoang
                              </button>
                            )}
                          </div>
                        </td>
                      </tr>
                    ));
                  })}
                </tbody>
              </table>
            </div>
          </div>

          {relatedBlocks.length > 0 && (
            <div className="card">
              <h3 className="card-title" style={{ marginBottom: 10 }}>Chặn lịch &amp; Bảo trì Cầu nâng trong ngày ({relatedBlocks.length})</h3>
              <div className="table-wrap" data-no-row-detail="true">
                <table>
                  <thead><tr><th>Mã chặn</th><th>Phạm vi</th><th>Khoang</th><th>Loại</th><th>Thời gian</th><th>Lý do</th></tr></thead>
                  <tbody>
                    {relatedBlocks.map((blk) => (
                      <tr key={blk.id || blk.blockCode} data-no-row-detail="true">
                        <td className="mono"><strong>{blk.blockCode}</strong></td>
                        <td>{blk.blockScope}</td>
                        <td className="mono">{blk.bayCode || 'Toàn xưởng'}</td>
                        <td><span className="badge warning">{blk.blockType}</span></td>
                        <td className="tnum">{fmtDT(blk.startDateTime)} → {fmtDT(blk.endDateTime)}</td>
                        <td>{blk.reason}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>
          )}
        </div>
      )}

      {tab === 'assign' && (
        <div className="mb-fp-grid-2">
          <form className="card" onSubmit={handleAssignSubmit}>
            <h3 className="card-title" style={{ marginBottom: 12 }}>
              {mode === 'appointment'
                ? `Phân bổ Khoang & KTV cho ${apptDetail.code}`
                : `Điều phối nhanh Lịch chưa gán vào ${decodedId}`}
            </h3>
            <div className="form-grid">
              {mode !== 'appointment' && (
                <div style={{ gridColumn: '1 / -1' }}>
                  <label>Chọn lịch hẹn chưa phân bổ *</label>
                  <select
                    required
                    value={assignForm.appointmentCode}
                    onChange={(e) => setAssignForm({ ...assignForm, appointmentCode: e.target.value })}
                  >
                    <option value="">-- Chọn lịch hẹn ({(board?.unassigned || []).length} đang chờ) --</option>
                    {(board?.unassigned || []).map((a) => (
                      <option key={a.code} value={a.code}>
                        {a.code} — {a.customerName} ({a.plate || a.phone}) · {fmtTime(a.preferredAt)} · {a.serviceType}
                      </option>
                    ))}
                  </select>
                </div>
              )}
              <div>
                <label>Khoang dịch vụ *</label>
                <select required value={assignForm.bayCode} onChange={(e) => setAssignForm({ ...assignForm, bayCode: e.target.value })}>
                  <option value="">-- Chọn khoang sẵn sàng --</option>
                  {(board?.bays || []).filter((b) => b.maintenanceStatus === 'Ready').map((b) => (
                    <option key={b.code} value={b.code}>
                      {b.code} — {b.name} ({b.utilizationPct}% tải)
                    </option>
                  ))}
                </select>
              </div>
              <div>
                <label>Kỹ thuật viên *</label>
                <select required value={assignForm.engineer} onChange={(e) => setAssignForm({ ...assignForm, engineer: e.target.value })}>
                  <option value="">-- Chọn KTV --</option>
                  {(board?.engineers || []).map((e) => (
                    <option key={e.code} value={e.name}>
                      {e.code} — {e.name} ({e.allocationPct}% tải · {e.skillLevel})
                    </option>
                  ))}
                </select>
              </div>
              <div style={{ gridColumn: '1 / -1' }}>
                <label>Cố vấn Dịch vụ (CVDV)</label>
                <select value={assignForm.advisorName} onChange={(e) => setAssignForm({ ...assignForm, advisorName: e.target.value })}>
                  <option value="">-- Giữ nguyên CVDV --</option>
                  {advisors.map((a) => (
                    <option key={a.code} value={a.fullName}>{a.fullName} ({a.dealerCode})</option>
                  ))}
                </select>
              </div>
            </div>
            <div style={{ marginTop: 14, display: 'flex', gap: 8, flexWrap: 'wrap' }}>
              <button type="submit" className="btn sm info" disabled={saving}>
                {saving ? 'Đang điều phối...' : '✓ Xác nhận Điều phối Khoang & KTV'}
              </button>
              {mode === 'appointment' && (apptDetail.status === 'AssignedBayAndTech' || apptDetail.status === 'CheckedIn') && (
                <button type="button" className="btn sm" disabled={saving} onClick={() => handleStartService(apptDetail.code)}>
                  Bắt đầu sửa chữa
                </button>
              )}
            </div>
          </form>

          {mode === 'bay' ? (
            <form className="card" onSubmit={handleBayBreakdown}>
              <h3 className="card-title" style={{ marginBottom: 12 }}>Khóa Khoang Khẩn cấp &amp; Tự động Chuyển lịch</h3>
              <p className="muted" style={{ marginTop: 0 }}>
                Khi cầu nâng {bayEntity.code} gặp sự cố hoặc cần bảo trì đột xuất, hệ thống sẽ tự động tìm khoang trống cùng chi nhánh và điều chuyển toàn bộ lịch trong ngày {date}.
              </p>
              <div className="form-grid">
                <div>
                  <label>Trạng thái khóa</label>
                  <select value={bdForm.maintenanceStatus} onChange={(e) => setBdForm({ ...bdForm, maintenanceStatus: e.target.value })}>
                    <option value="Broken">Broken (Hỏng đột xuất)</option>
                    <option value="Maintenance">Maintenance (Bảo trì định kỳ)</option>
                  </select>
                </div>
                <div>
                  <label>Ngày áp dụng</label>
                  <input readOnly value={date} />
                </div>
                <div style={{ gridColumn: '1 / -1' }}>
                  <label>Lý do khóa khoang *</label>
                  <input required value={bdForm.reason} onChange={(e) => setBdForm({ ...bdForm, reason: e.target.value })} />
                </div>
              </div>
              <div style={{ marginTop: 14 }}>
                <button type="submit" className="btn sm danger" disabled={saving}>
                  {saving ? 'Đang xử lý...' : `Khóa ${bayEntity.code} & Điều chuyển ${bayEntity.bookedCount} lịch`}
                </button>
              </div>
            </form>
          ) : (
            <div className="card">
              <h3 className="card-title" style={{ marginBottom: 12 }}>
                Hàng đợi Chưa phân Khoang / KTV ngày {date} ({(board?.unassigned || []).length})
              </h3>
              <div className="table-wrap" data-no-row-detail="true">
                <table>
                  <thead><tr><th>Mã hẹn</th><th>Khách / Xe</th><th>Giờ hẹn</th><th>Trạng thái</th><th>Chọn</th></tr></thead>
                  <tbody>
                    {(board?.unassigned || []).length === 0 && (
                      <tr><td colSpan={5} className="muted">Tất cả lịch ngày {date} đã được phân bổ đầy đủ.</td></tr>
                    )}
                    {(board?.unassigned || []).map((a) => (
                      <tr
                        key={a.code}
                        data-no-row-detail="true"
                        onClick={() => navigate(`/dispatch/${encodeURIComponent(a.code)}?date=${encodeURIComponent(date)}`)}
                        style={{ cursor: 'pointer', background: assignForm.appointmentCode === a.code ? '#eff6ff' : undefined }}
                      >
                        <td className="mono"><strong>{a.code}</strong></td>
                        <td><strong>{a.customerName}</strong><div className="muted mono">{a.plate || a.phone}</div></td>
                        <td className="tnum">{fmtTime(a.preferredAt)}</td>
                        <td><StatusBadge status={a.status} /></td>
                        <td onClick={(e) => e.stopPropagation()}>
                          <button
                            type="button"
                            className="btn xs ghost"
                            onClick={() => setAssignForm((prev) => ({ ...prev, appointmentCode: a.code }))}
                          >
                            Nạp form
                          </button>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>
          )}
        </div>
      )}

      {tab === 'history' && (
        <div style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
          {techShifts.length > 0 && (
            <div className="card">
              <h3 className="card-title" style={{ marginBottom: 12 }}>Lịch Ca trực Kỹ thuật viên ({date})</h3>
              <div className="table-wrap" data-no-row-detail="true">
                <table>
                  <thead><tr><th>Mã KTV</th><th>Kỹ thuật viên</th><th>Ca trực</th><th>Giờ làm</th><th>Nghỉ trưa</th><th>Trạng thái</th><th>Khoang ưu tiên</th></tr></thead>
                  <tbody>
                    {techShifts.map((s) => (
                      <tr key={s.id} data-no-row-detail="true">
                        <td className="mono"><strong>{s.engineerCode}</strong></td>
                        <td>{s.engineerName}</td>
                        <td>{s.shiftCode}</td>
                        <td className="tnum">{s.startTime} – {s.endTime}</td>
                        <td className="tnum">{s.breakStart} – {s.breakEnd}</td>
                        <td><span className={`badge ${s.shiftStatus === 'Working' ? 'success' : 'warning'}`}>{s.shiftStatus}</span></td>
                        <td className="mono">{s.overrideBayCode || '—'}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>
          )}

          <div className="card">
            <h3 className="card-title" style={{ marginBottom: 12 }}>Nhật ký Điều phối &amp; Chuyển trạng thái ({relatedAudits.length})</h3>
            <div className="table-wrap" data-no-row-detail="true">
              <table>
                <thead><tr><th>Thời điểm</th><th>Mã lịch</th><th>Hành động</th><th>Chuyển trạng thái</th><th>Người thực hiện</th><th>Chi tiết</th></tr></thead>
                <tbody>
                  {relatedAudits.length === 0 && (
                    <tr><td colSpan={6} className="muted">Chưa có nhật ký điều phối liên quan trong ngày {date}.</td></tr>
                  )}
                  {relatedAudits.map((l) => (
                    <tr key={l.id} data-no-row-detail="true">
                      <td className="tnum">{fmtDT(l.createdAt)}</td>
                      <td className="mono"><strong>{l.entityCode}</strong></td>
                      <td><span className="badge primary">{l.action}</span></td>
                      <td className="mono">{l.fromStatus || '—'} → {l.toStatus || '—'}</td>
                      <td>{l.actor || '—'}</td>
                      <td>{l.detail || '—'}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
