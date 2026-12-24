import React, { useCallback, useEffect, useMemo, useState } from 'react';
import { useLocation, useNavigate, useParams } from 'react-router-dom';
import { api, downloadExport, exportTable, fmtDT, fmtMoney } from '../api';
import { Icon, StatePipeline, StatusBadge } from '../components/UiKit';
import { useVinaPageExport } from '../vinacore-ui';

const DEPOSIT_TEXT = { Pending: 'Chờ thu cọc', Held: 'Đang giữ cọc', Applied: 'Đã cấn trừ', Refunded: 'Đã hoàn cọc', Forfeited: 'Mất cọc' };

export default function AppointmentDetailPage({ onOpenAction, onToast, refreshKey, onSaved }) {
  const { code } = useParams();
  const navigate = useNavigate();
  const location = useLocation();
  const isNew = !code || code === 'new';

  const prefill = location.state?.prefill || {};
  const [tab, setTab] = useState('overview');
  const [loading, setLoading] = useState(!isNew);
  const [saving, setSaving] = useState(false);
  const [detail, setDetail] = useState(null);

  const [dealers, setDealers] = useState([]);
  const [services, setServices] = useState([]);
  const [bays, setBays] = useState([]);
  const [engineers, setEngineers] = useState([]);
  const [advisors, setAdvisors] = useState([]);
  const [vehicles, setVehicles] = useState([]);
  const [queriedVehicle, setQueriedVehicle] = useState(null);

  // Create form state (/appointments/new)
  const [form, setForm] = useState(() => {
    const defTime = new Date(Date.now() + 2 * 3600000);
    const localIso = new Date(defTime.getTime() - defTime.getTimezoneOffset() * 60000).toISOString().slice(0, 16);
    return {
      customerName: prefill.customerName || '',
      phone: prefill.phone || '',
      plate: prefill.plate || '',
      vin: prefill.vin || '',
      dealerCode: prefill.dealerCode || 'VN001',
      serviceCode: prefill.serviceCode || 'BD-10K',
      serviceType: prefill.serviceType || 'Bảo dưỡng 10.000 km',
      preferredAt: prefill.preferredAt || localIso,
      bayCode: prefill.bayCode || '',
      advisorName: prefill.advisorName || '',
      estimatedMinutes: prefill.estimatedMinutes || 60,
      estimatedCost: prefill.estimatedCost || 1850000,
      odometerAtBooking: prefill.odometerAtBooking || '',
      isWalkIn: false,
      consentAccepted: true,
      note: prefill.note || ''
    };
  });

  // Inline assign & deposit states (/appointments/:code)
  const [assignForm, setAssignForm] = useState({ bayCode: '', engineer: '', advisorName: '' });
  const [depositAmt, setDepositAmt] = useState(500000);
  const [depositNote, setDepositNote] = useState('Thu cọc giữ lịch tại quầy');

  const loadMasters = useCallback(async () => {
    const [d, s, b, e, a, v] = await Promise.all([
      api('/api/v1/masters/dealers?pageSize=50').catch(() => ({ items: [] })),
      api('/api/v1/masters/service-catalogs?pageSize=50').catch(() => ({ items: [] })),
      api('/api/bays?pageSize=50').catch(() => ({ items: [] })),
      api('/api/engineers?pageSize=50').catch(() => ({ items: [] })),
      api('/api/v1/masters/advisors?pageSize=50').catch(() => ({ items: [] })),
      api('/api/v1/masters/customers?pageSize=50').catch(() => ({ items: [] }))
    ]);
    setDealers(d.items || []);
    setServices(s.items || []);
    setBays(b.items || []);
    setEngineers(e.items || []);
    setAdvisors(a.items || []);
    setVehicles(v.items || []);
  }, []);

  const loadDetail = useCallback(async () => {
    if (isNew) {
      setDetail(null);
      setLoading(false);
      return;
    }
    setLoading(true);
    try {
      const d = await api(`/api/appointments/${encodeURIComponent(code)}`);
      setDetail(d);
      setAssignForm({
        bayCode: d.bayCode || '',
        engineer: d.engineer || '',
        advisorName: d.advisorName || ''
      });
      setDepositAmt(Number(d.depositAmount || 500000));
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast?.(false, err.message);
    } finally {
      setLoading(false);
    }
  }, [code, isNew, onToast]);

  useEffect(() => { loadMasters(); }, [loadMasters]);
  useEffect(() => { loadDetail(); }, [loadDetail, refreshKey]);

  const matchedService = useMemo(() => {
    if (!detail) return null;
    return services.find(s => s.serviceCode === detail.serviceCode || s.name === detail.serviceType) || null;
  }, [detail, services]);

  const localMatchedVehicle = useMemo(() => {
    const vin = (detail?.vin || form.vin || '').trim().toLowerCase();
    const plate = (detail?.plate || form.plate || '').trim().toLowerCase();
    if (!vin && !plate) return null;
    return vehicles.find(v =>
      (vin && String(v.vin || '').toLowerCase() === vin) ||
      (plate && String(v.plate || '').toLowerCase() === plate)
    ) || null;
  }, [detail, form.vin, form.plate, vehicles]);

  useEffect(() => {
    const vin = (detail?.vin || form.vin || '').trim();
    const plate = (detail?.plate || form.plate || '').trim();
    const q = vin || plate;
    if (!q || localMatchedVehicle) {
      setQueriedVehicle(null);
      return;
    }
    let cancelled = false;
    const timer = setTimeout(async () => {
      try {
        const res = await api(`/api/v1/masters/customers?q=${encodeURIComponent(q)}&pageSize=15`);
        if (cancelled) return;
        const vinL = vin.toLowerCase();
        const plateL = plate.toLowerCase();
        const hit = (res.items || []).find(v =>
          (vinL && String(v.vin || '').toLowerCase() === vinL) ||
          (plateL && String(v.plate || '').toLowerCase() === plateL)
        ) || null;
        setQueriedVehicle(hit);
      } catch {
        if (!cancelled) setQueriedVehicle(null);
      }
    }, 250);
    return () => {
      cancelled = true;
      clearTimeout(timer);
    };
  }, [detail?.vin, detail?.plate, form.vin, form.plate, localMatchedVehicle]);

  const matchedVehicle = localMatchedVehicle || queriedVehicle;

  const isConfirmAssignStatus = Boolean(detail && (detail.status === 'Requested' || detail.status === 'Waitlisted'));
  const canInlineAssign = Boolean(
    detail && ['Requested', 'Waitlisted', 'Confirmed', 'CheckedIn', 'AssignedBayAndTech'].includes(detail.status)
  );

  useVinaPageExport(
    !isNew && detail ? {
      title: `Hồ sơ Lịch hẹn ${detail.code}`,
      onExportExcel: () => exportTable(
        'xlsx',
        `Hồ sơ Lịch hẹn ${detail.code} — ${detail.customerName}`,
        ['Hạng mục', 'Thông tin'],
        [
          ['Mã lịch hẹn', detail.code],
          ['Trạng thái', detail.statusText || detail.status],
          ['Khách hàng / SĐT', `${detail.customerName} · ${detail.phone}`],
          ['Biển số / VIN', `${detail.plate || '—'} · ${detail.vin || '—'}`],
          ['Dịch vụ', `${detail.serviceType} (${detail.estimatedMinutes}p)`],
          ['Thời gian hẹn', fmtDT(detail.preferredAt)],
          ['Khoang / KTV', `${detail.bayCode || 'Chưa gán'} / ${detail.engineer || 'Chưa gán'}`],
          ['Số RO / CVDV', `${detail.roNo || '—'} / ${detail.advisorName || '—'}`],
          ['Dự toán / Thực thu', `${fmtMoney(detail.estimatedCost)} / ${fmtMoney(detail.actualCost ?? detail.estimatedCost)}`]
        ],
        `lich-hen-${detail.code}`
      ),
      onExportPdf: () => downloadExport(`/api/v1/export/bookings/${encodeURIComponent(detail.code)}/slip.pdf`, `phieu-hen-${detail.code}.pdf`)
    } : null,
    [isNew, detail]
  );

  const onServiceChange = (svcCode) => {
    const found = services.find((x) => x.serviceCode === svcCode);
    if (found) {
      setForm((f) => ({
        ...f,
        serviceCode: found.serviceCode,
        serviceType: found.name,
        estimatedMinutes: found.stdDurationMinutes,
        estimatedCost: found.estimatedTotalCost
      }));
    } else {
      setForm((f) => ({ ...f, serviceCode: svcCode }));
    }
  };

  const handleCreate = async (e) => {
    e.preventDefault();
    if (!form.consentAccepted) {
      onToast?.(false, 'Cần xác nhận đồng thuận xử lý dữ liệu cá nhân (NĐ 13/2023) trước khi đặt lịch.');
      return;
    }
    setSaving(true);
    try {
      const payload = {
        ...form,
        odometerAtBooking: form.odometerAtBooking ? Number(form.odometerAtBooking) : null,
        estimatedMinutes: Number(form.estimatedMinutes || 60),
        estimatedCost: Number(form.estimatedCost || 0),
        bayCode: form.bayCode || null,
        advisorName: form.advisorName || null
      };
      const res = await api('/api/book', { method: 'POST', body: payload });
      onToast?.(true, `Đã tạo lịch hẹn ${res.code}`);
      onSaved?.();
      navigate(`/appointments/${encodeURIComponent(res.code)}`);
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast?.(false, err.message);
    } finally {
      setSaving(false);
    }
  };

  const stepQuick = async (url, label) => {
    setSaving(true);
    try {
      await api(url, { method: 'POST', body: {} });
      onToast?.(true, label);
      await loadDetail();
      onSaved?.();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast?.(false, err.message);
    } finally {
      setSaving(false);
    }
  };

  const handleInlineAssign = async (e) => {
    e.preventDefault();
    if (!detail || !canInlineAssign) return;
    if (!assignForm.bayCode || !assignForm.engineer) {
      onToast?.(false, 'Vui lòng chọn cả Khoang dịch vụ và Kỹ thuật viên.');
      return;
    }
    setSaving(true);
    try {
      const endpoint = isConfirmAssignStatus
        ? `/api/appointments/${encodeURIComponent(detail.code)}/confirm`
        : `/api/appointments/${encodeURIComponent(detail.code)}/assign`;
      await api(endpoint, {
        method: 'POST',
        body: {
          bayCode: assignForm.bayCode,
          engineer: assignForm.engineer,
          advisorName: assignForm.advisorName || null
        }
      });
      onToast?.(
        true,
        isConfirmAssignStatus
          ? `Đã xác nhận & phân bổ khoang ${assignForm.bayCode} / KTV ${assignForm.engineer} cho ${detail.code}`
          : `Đã phân bổ khoang ${assignForm.bayCode} & KTV ${assignForm.engineer} cho ${detail.code}`
      );
      await loadDetail();
      onSaved?.();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast?.(false, err.message);
    } finally {
      setSaving(false);
    }
  };

  const handleDepositAction = async (act) => {
    if (!detail) return;
    setSaving(true);
    try {
      await api(`/api/appointments/${encodeURIComponent(detail.code)}/deposit`, {
        method: 'POST',
        body: { action: act, amount: Number(depositAmt || 0), note: depositNote }
      });
      onToast?.(true, `Đã cập nhật tiền cọc ${detail.code} (${act})`);
      await loadDetail();
      onSaved?.();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast?.(false, err.message);
    } finally {
      setSaving(false);
    }
  };

  /* ======================= CREATE MODE (/appointments/new) ======================= */
  if (isNew) {
    return (
      <div className="mb-fp-page">
        <div className="card">
          <div className="mb-fp-head-top">
            <div style={{ display: 'flex', alignItems: 'center', gap: 10, flexWrap: 'wrap' }}>
              <button type="button" className="btn sm ghost" onClick={() => navigate('/appointments')}>
                ← Danh sách Lịch hẹn
              </button>
              <span className="badge primary">Đặt lịch hẹn mới</span>
            </div>
            <button type="submit" form="fpNewBookingForm" className="btn sm" disabled={saving || !form.consentAccepted}>
              <Icon name="plus" size={14} /> {saving ? 'Đang tạo lịch hẹn...' : 'Lưu & Tạo Lịch hẹn'}
            </button>
          </div>
          <h2 style={{ margin: '10px 0 4px', fontSize: 20 }}>Tiếp nhận &amp; Tạo Lịch hẹn Dịch vụ Xưởng 3S</h2>
          <div className="muted">Kiểm tra trùng lịch Khoang tự động, định mức thời gian gói bảo dưỡng và đồng thuận NĐ 13/2023</div>
        </div>

        <form id="fpNewBookingForm" onSubmit={handleCreate} className="mb-fp-grid-2">
          <div className="card">
            <h3 className="card-title" style={{ marginBottom: 12 }}>1. Thông tin Khách hàng &amp; Xe</h3>
            <div className="form-grid">
              <div>
                <label>Tên khách hàng *</label>
                <input required value={form.customerName} onChange={(e) => setForm({ ...form, customerName: e.target.value })} placeholder="Nguyễn Văn A" />
              </div>
              <div>
                <label>Số điện thoại *</label>
                <input required value={form.phone} onChange={(e) => setForm({ ...form, phone: e.target.value })} placeholder="0903112233" />
              </div>
              <div>
                <label>Biển số xe</label>
                <input value={form.plate} onChange={(e) => setForm({ ...form, plate: e.target.value })} placeholder="30K-688.88" />
              </div>
              <div>
                <label>Số khung (VIN)</label>
                <input value={form.vin} onChange={(e) => setForm({ ...form, vin: e.target.value })} placeholder="KMHCT41DBRU..." />
              </div>
              <div>
                <label>Số Odo hiện tại (km)</label>
                <input type="number" min="0" value={form.odometerAtBooking} onChange={(e) => setForm({ ...form, odometerAtBooking: e.target.value })} placeholder="10000" />
              </div>
              <div>
                <label>Chi nhánh Xưởng</label>
                <select value={form.dealerCode} onChange={(e) => setForm({ ...form, dealerCode: e.target.value })}>
                  {dealers.length === 0 && <option value="VN001">VN001 - Cầu Giấy</option>}
                  {dealers.map((d) => <option key={d.code} value={d.code}>{d.code} — {d.name}</option>)}
                </select>
              </div>
            </div>
            {(matchedVehicle?.openRecallCount > 0 || matchedVehicle?.activeRecallCode) && (
              <div className="flash err" style={{ marginTop: 12 }}>
                <span>⚠ Cảnh báo Triệu hồi (Recall): Xe {matchedVehicle.plate || matchedVehicle.vin} có {matchedVehicle.openRecallCount > 0 ? `${matchedVehicle.openRecallCount} chiến dịch triệu hồi đang mở` : `chiến dịch triệu hồi ${matchedVehicle.activeRecallCode} đang mở`}!</span>
              </div>
            )}
            <div style={{ marginTop: 12 }}>
              <label>Ghi chú yêu cầu tiếp nhận</label>
              <textarea rows={3} value={form.note} onChange={(e) => setForm({ ...form, note: e.target.value })} placeholder="Mô tả tình trạng xe, yêu cầu phụ tùng..." />
            </div>
          </div>

          <div className="card">
            <h3 className="card-title" style={{ marginBottom: 12 }}>2. Gói Dịch vụ, Thời gian &amp; Phân bổ Khoang</h3>
            <div className="form-grid">
              <div>
                <label>Gói dịch vụ chuẩn</label>
                <select value={form.serviceCode} onChange={(e) => onServiceChange(e.target.value)}>
                  <option value="">-- Nhập tự do --</option>
                  {services.map((s) => <option key={s.serviceCode} value={s.serviceCode}>{s.serviceCode} — {s.name} ({s.stdDurationMinutes}p)</option>)}
                </select>
              </div>
              <div>
                <label>Tên dịch vụ hiển thị</label>
                <input value={form.serviceType} onChange={(e) => setForm({ ...form, serviceType: e.target.value })} />
              </div>
              <div>
                <label>Thời gian hẹn *</label>
                <input type="datetime-local" required value={form.preferredAt} onChange={(e) => setForm({ ...form, preferredAt: e.target.value })} />
              </div>
              <div>
                <label>Khoang dự kiến</label>
                <select value={form.bayCode} onChange={(e) => setForm({ ...form, bayCode: e.target.value })}>
                  <option value="">Chưa gán khoang (giữ chỗ chung)</option>
                  {bays.filter((b) => b.active && b.maintenanceStatus === 'Ready').map((b) => (
                    <option key={b.code} value={b.code}>{b.code} — {b.name} ({b.bayType})</option>
                  ))}
                </select>
              </div>
              <div>
                <label>Cố vấn dịch vụ (CVDV)</label>
                <select value={form.advisorName} onChange={(e) => setForm({ ...form, advisorName: e.target.value })}>
                  <option value="">-- Tự động phân bổ --</option>
                  {advisors.map((a) => <option key={a.code} value={a.fullName}>{a.fullName} ({a.dealerCode})</option>)}
                </select>
              </div>
              <div>
                <label>Thời lượng dự kiến (phút)</label>
                <input type="number" min="15" step="15" value={form.estimatedMinutes} onChange={(e) => setForm({ ...form, estimatedMinutes: e.target.value })} />
              </div>
              <div>
                <label>Dự toán chi phí (VND)</label>
                <input type="number" min="0" step="50000" value={form.estimatedCost} onChange={(e) => setForm({ ...form, estimatedCost: e.target.value })} />
              </div>
            </div>
            <div style={{ display: 'flex', flexDirection: 'column', gap: 10, marginTop: 14, padding: 12, borderRadius: 10, background: '#f8fafc', border: '1px solid var(--border)' }}>
              <label style={{ display: 'inline-flex', alignItems: 'center', gap: 8, margin: 0, cursor: 'pointer' }}>
                <input type="checkbox" checked={form.isWalkIn} onChange={(e) => setForm({ ...form, isWalkIn: e.target.checked })} />
                <span>Khách vãng lai (Walk-in)</span>
              </label>
              <label style={{ display: 'inline-flex', alignItems: 'center', gap: 8, margin: 0, cursor: 'pointer' }}>
                <input type="checkbox" checked={form.consentAccepted} onChange={(e) => setForm({ ...form, consentAccepted: e.target.checked })} />
                <span><b>[Bắt buộc NĐ 13/2023]</b> Khách hàng đồng ý xử lý thông tin cá nhân &amp; gửi SMS/ZNS nhắc lịch</span>
              </label>
            </div>
            <div style={{ marginTop: 16, display: 'flex', justifyContent: 'flex-end', gap: 8 }}>
              <button type="button" className="btn ghost" onClick={() => navigate('/appointments')}>Hủy bỏ</button>
              <button type="submit" className="btn" disabled={saving || !form.consentAccepted}>
                {saving ? 'Đang lưu...' : 'Tạo Lịch hẹn'}
              </button>
            </div>
          </div>
        </form>
      </div>
    );
  }

  /* ======================= DETAIL MODE (/appointments/:code) ======================= */
  if (loading && !detail) {
    return <div className="card"><div className="muted">Đang tải hồ sơ Lịch hẹn {code}...</div></div>;
  }

  if (!detail) {
    return (
      <div className="card">
        <h3>Không tìm thấy Lịch hẹn {code}</h3>
        <button type="button" className="btn sm ghost" onClick={() => navigate('/appointments')}>← Quay lại Danh sách Lịch hẹn</button>
      </div>
    );
  }

  return (
    <div className="mb-fp-page">
      <div className="card">
        <div className="mb-fp-head-top">
          <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
            <button type="button" className="btn sm ghost" onClick={() => navigate('/appointments')}>← Danh sách Lịch hẹn</button>
            <span className="badge primary mono">{detail.code}</span>
            <StatusBadge status={detail.status} />
            <span className="badge secondary">{detail.dealerCode} · {detail.channelCode || 'Portal'}</span>
            {detail.roNo && <span className="badge info mono">RO: {detail.roNo}</span>}
          </div>
          <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap' }}>
            <button
              type="button"
              className="btn sm ghost"
              onClick={() => downloadExport(`/api/v1/export/bookings/${encodeURIComponent(detail.code)}/slip.pdf`, `phieu-hen-${detail.code}.pdf`).catch((e) => onToast?.(false, e.message))}
            >
              <Icon name="pdf" size={14} /> In Phiếu hẹn PDF
            </button>
            {detail.status === 'Requested' && (
              <button type="button" className="btn sm info" onClick={() => onOpenAction(detail, 'confirm')}>Xác nhận (SMS/ZNS)</button>
            )}
            {(detail.status === 'Confirmed' || detail.status === 'Requested') && (
              <button type="button" className="btn sm" onClick={() => onOpenAction(detail, 'checkin')}>Check-in (Mở RO)</button>
            )}
            {(detail.status === 'AssignedBayAndTech' || detail.status === 'CheckedIn') && (
              <button type="button" className="btn sm" disabled={saving} onClick={() => stepQuick(`/api/appointments/${detail.code}/start-service`, `Đã đưa xe ${detail.code} vào khoang`)}>Bắt đầu sửa</button>
            )}
            {detail.status === 'InService' && (
              <button type="button" className="btn sm warning" onClick={() => onOpenAction(detail, 'qc')}>Kiểm tra QC</button>
            )}
            {(detail.status === 'QualityCheck' || detail.status === 'InService') && (
              <button type="button" className="btn sm info" disabled={saving} onClick={() => stepQuick(`/api/appointments/${detail.code}/ready-pickup`, `${detail.code} đã sẵn sàng giao xe`)}>Sẵn sàng giao</button>
            )}
            {['CheckedIn', 'AssignedBayAndTech', 'InService', 'QualityCheck', 'ReadyForPickup'].includes(detail.status) && (
              <button type="button" className="btn sm success" onClick={() => onOpenAction(detail, 'done')}>Hoàn tất</button>
            )}
            {!['Done', 'Cancelled', 'NoShow', 'Rescheduled'].includes(detail.status) && (
              <>
                <button type="button" className="btn sm ghost" onClick={() => onOpenAction(detail, 'reschedule')}>Dời lịch</button>
                <button type="button" className="btn sm danger" onClick={() => onOpenAction(detail, 'cancel')}>Hủy / No-Show</button>
              </>
            )}
            {['Cancelled', 'NoShow', 'Done'].includes(detail.status) && (
              <button type="button" className="btn sm ghost" onClick={() => onOpenAction(detail, 'reopen')}>Mở lại</button>
            )}
          </div>
        </div>

        <h2 style={{ margin: '10px 0 4px', fontSize: 21 }}>{detail.customerName} — {detail.plate || 'Chưa gắn biển số'}</h2>
        <div className="muted" style={{ marginBottom: 12 }}>
          SĐT: <strong className="mono">{detail.phone}</strong> · VIN: <strong className="mono">{detail.vin || '—'}</strong> · Dịch vụ: <strong>{detail.serviceType}</strong> · Hẹn lúc: <strong>{fmtDT(detail.preferredAt)}</strong>
        </div>

        <StatePipeline status={detail.status} />
      </div>

      <div className="mb-fp-kpis">
        <div className="mb-fp-kpi">
          <span className="muted">Dự toán / Thực thu</span>
          <strong className="tnum" style={{ fontSize: 18 }}>{fmtMoney(detail.estimatedCost)}</strong>
          <span className="muted">Thực thu: {detail.actualCost != null ? fmtMoney(detail.actualCost) : 'Chưa quyết toán'}</span>
        </div>
        <div className="mb-fp-kpi">
          <span className="muted">Khoang &amp; Kỹ thuật viên</span>
          <strong style={{ fontSize: 18 }}>{detail.bayCode || 'Chưa gán khoang'}</strong>
          <span className="muted">KTV: {detail.engineer || 'Chưa phân công'}</span>
        </div>
        <div className="mb-fp-kpi">
          <span className="muted">Thời lượng &amp; Khung giờ</span>
          <strong className="tnum" style={{ fontSize: 18 }}>{detail.estimatedMinutes} phút (+{detail.bufferMinutes || 0}p)</strong>
          <span className="muted">Xong dự kiến: {fmtDT(detail.plannedEndAt)}</span>
        </div>
        <div className="mb-fp-kpi">
          <span className="muted">Cọc giữ lịch &amp; Audit</span>
          <strong className="tnum" style={{ fontSize: 18 }}>{detail.depositAmount ? fmtMoney(detail.depositAmount) : 'Chưa thu cọc'}</strong>
          <span className="muted">{DEPOSIT_TEXT[detail.depositStatus] || 'Không cần cọc'} · {(detail.auditLogs || []).length} nhật ký</span>
        </div>
      </div>

      <div className="mb-fp-tabs">
        {[
          { k: 'overview', l: '1. Thông tin Lịch hẹn & Xe' },
          { k: 'service', l: '2. Dịch vụ & Gói Phụ tùng' },
          { k: 'dispatch', l: '3. Phân bổ Khoang & KTV' },
          { k: 'audit', l: `4. Triệu hồi & Audit (${(detail.auditLogs || []).length})` }
        ].map(t => (
          <button key={t.k} type="button" className={`mb-fp-tab ${tab === t.k ? 'active' : ''}`} onClick={() => setTab(t.k)}>
            {t.l}
          </button>
        ))}
      </div>

      {tab === 'overview' && (
        <div className="mb-fp-grid-2">
          <div className="card">
            <h3 className="card-title" style={{ marginBottom: 12 }}>Hồ sơ Khách hàng &amp; Phương tiện</h3>
            <div className="mb-kv-grid">
              <div><div className="muted">Khách hàng</div><strong>{detail.customerName}</strong></div>
              <div><div className="muted">Số điện thoại</div><strong className="mono">{detail.phone}</strong></div>
              <div><div className="muted">Biển số xe</div><strong className="mono">{detail.plate || '—'}</strong></div>
              <div><div className="muted">Số khung (VIN)</div><strong className="mono">{detail.vin || '—'}</strong></div>
              <div><div className="muted">Số Odo lúc đặt</div><strong className="tnum">{detail.odometerAtBooking ? `${Number(detail.odometerAtBooking).toLocaleString('vi-VN')} km` : '—'}</strong></div>
              <div><div className="muted">Kênh đặt lịch</div><strong>{detail.channelCode || 'Portal'} {detail.isWalkIn ? '· Walk-in' : ''}</strong></div>
              <div style={{ gridColumn: '1 / -1' }}>
                <div className="muted">Ghi chú yêu cầu tiếp nhận</div>
                <div style={{ marginTop: 4, padding: 10, borderRadius: 8, background: '#f8fafc', border: '1px solid var(--border)' }}>
                  {detail.note || 'Không có ghi chú bổ sung.'}
                </div>
              </div>
            </div>
          </div>

          <div className="card">
            <h3 className="card-title" style={{ marginBottom: 12 }}>Thông tin Điều phối &amp; Lệnh sửa chữa (RO)</h3>
            <div className="mb-kv-grid">
              <div><div className="muted">Chi nhánh Xưởng</div><strong>{detail.dealerCode}</strong></div>
              <div><div className="muted">Số Lệnh sửa chữa (RO)</div><strong className="mono">{detail.roNo || 'Chưa Check-in mở RO'}</strong></div>
              <div><div className="muted">Cố vấn Dịch vụ (CVDV)</div><strong>{detail.advisorName || 'Chưa gán'}</strong></div>
              <div><div className="muted">Thời gian hẹn</div><strong className="tnum">{fmtDT(detail.preferredAt)}</strong></div>
              <div><div className="muted">Dự kiến hoàn tất</div><strong className="tnum">{fmtDT(detail.plannedEndAt)}</strong></div>
              <div><div className="muted">Trạng thái hiện tại</div><div><StatusBadge status={detail.status} /></div></div>
            </div>
          </div>
        </div>
      )}

      {tab === 'service' && (
        <div className="mb-fp-grid-2">
          <div className="card">
            <h3 className="card-title" style={{ marginBottom: 12 }}>Gói Dịch vụ &amp; Định mức Chi phí</h3>
            <div className="mb-kv-grid">
              <div><div className="muted">Mã gói dịch vụ</div><strong className="mono">{detail.serviceCode || matchedService?.serviceCode || 'CUSTOM'}</strong></div>
              <div><div className="muted">Tên dịch vụ</div><strong>{detail.serviceType}</strong></div>
              <div><div className="muted">Thời lượng tiêu chuẩn</div><strong className="tnum">{detail.estimatedMinutes} phút (+{detail.bufferMinutes || 0}p buffer)</strong></div>
              <div><div className="muted">Thời gian thực tế</div><strong className="tnum">{detail.actualMinutes ? `${detail.actualMinutes} phút` : 'Chưa chốt'}</strong></div>
              <div><div className="muted">Dự toán tổng chi phí</div><strong className="tnum">{fmtMoney(detail.estimatedCost)}</strong></div>
              <div><div className="muted">Doanh thu thực thu</div><strong className="tnum">{detail.actualCost != null ? fmtMoney(detail.actualCost) : '—'}</strong></div>
              {matchedService && (
                <>
                  <div><div className="muted">Nhóm kỹ năng yêu cầu</div><strong>{matchedService.requiredSkill || 'Bảo dưỡng chuẩn'}</strong></div>
                  <div><div className="muted">Loại khoang khuyến nghị</div><strong>{matchedService.requiredBayType || 'Chung'}</strong></div>
                  <div style={{ gridColumn: '1 / -1' }}>
                    <div className="muted">Danh mục phụ tùng / công việc trong gói</div>
                    <div>{matchedService.description || matchedService.partsIncluded || 'Dầu động cơ chính hãng, lọc dầu, kiểm tra 24 hạng mục an toàn'}</div>
                  </div>
                </>
              )}
            </div>
          </div>

          <div className="card">
            <h3 className="card-title" style={{ marginBottom: 12 }}>Quản lý Tiền cọc Giữ lịch &amp; Phụ tùng Đặt trước</h3>
            <div className="mb-kv-grid" style={{ marginBottom: 14 }}>
              <div><div className="muted">Trạng thái tiền cọc</div><strong>{DEPOSIT_TEXT[detail.depositStatus] || 'Không cần cọc'}</strong></div>
              <div><div className="muted">Số tiền cọc hiện giữ</div><strong className="tnum">{fmtMoney(detail.depositAmount || 0)}</strong></div>
            </div>
            <div className="form-grid" style={{ marginBottom: 12 }}>
              <div>
                <label>Số tiền cọc (VND)</label>
                <input type="number" min="0" step="100000" value={depositAmt} onChange={(e) => setDepositAmt(e.target.value)} />
              </div>
              <div>
                <label>Ghi chú thu ngân</label>
                <input value={depositNote} onChange={(e) => setDepositNote(e.target.value)} />
              </div>
            </div>
            <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
              <button type="button" className="btn sm" disabled={saving} onClick={() => handleDepositAction('Hold')}>Thu cọc (Hold)</button>
              <button type="button" className="btn sm success" disabled={saving || detail.depositStatus !== 'Held'} onClick={() => handleDepositAction('Apply')}>Cấn trừ cọc vào hóa đơn (Apply)</button>
              <button type="button" className="btn sm ghost" disabled={saving || detail.depositStatus !== 'Held'} onClick={() => handleDepositAction('Refund')}>Hoàn cọc (Refund)</button>
            </div>
          </div>
        </div>
      )}

      {tab === 'dispatch' && (
        <div className="mb-fp-grid-2">
          <form className="card" onSubmit={handleInlineAssign}>
            <h3 className="card-title" style={{ marginBottom: 12 }}>Phân bổ / Điều chuyển Khoang &amp; Kỹ thuật viên</h3>
            {!canInlineAssign ? (
              <div className="muted" style={{ padding: 12, borderRadius: 8, background: '#f8fafc', border: '1px solid var(--border)', marginBottom: 14 }}>
                Lịch hẹn đang ở trạng thái <strong>{detail.statusText || detail.status}</strong> — không hỗ trợ phân bổ lại khoang &amp; KTV trực tiếp.
                <div style={{ marginTop: 6 }}>
                  Khoang hiện tại: <strong>{detail.bayCode || 'Chưa gán'}</strong> · KTV: <strong>{detail.engineer || 'Chưa phân công'}</strong> · CVDV: <strong>{detail.advisorName || 'Chưa gán'}</strong>
                </div>
              </div>
            ) : (
              <div className="form-grid">
                <div>
                  <label>Khoang dịch vụ (Cầu nâng) *</label>
                  <select required value={assignForm.bayCode} onChange={(e) => setAssignForm({ ...assignForm, bayCode: e.target.value })}>
                    <option value="">-- Chọn khoang sẵn sàng --</option>
                    {bays.filter((b) => b.active && b.maintenanceStatus === 'Ready').map((b) => (
                      <option key={b.code} value={b.code}>{b.code} — {b.name} ({b.bayType})</option>
                    ))}
                  </select>
                </div>
                <div>
                  <label>Kỹ thuật viên phụ trách *</label>
                  <select required value={assignForm.engineer} onChange={(e) => setAssignForm({ ...assignForm, engineer: e.target.value })}>
                    <option value="">-- Chọn KTV --</option>
                    {engineers.filter((x) => x.active).map((x) => (
                      <option key={x.code} value={x.name}>{x.code} — {x.name} ({x.skill})</option>
                    ))}
                  </select>
                </div>
                <div style={{ gridColumn: '1 / -1' }}>
                  <label>Cố vấn Dịch vụ (CVDV)</label>
                  <select value={assignForm.advisorName} onChange={(e) => setAssignForm({ ...assignForm, advisorName: e.target.value })}>
                    <option value="">-- Giữ nguyên --</option>
                    {advisors.map((a) => <option key={a.code} value={a.fullName}>{a.fullName} ({a.dealerCode})</option>)}
                  </select>
                </div>
              </div>
            )}
            <div style={{ marginTop: 14, display: 'flex', gap: 8 }}>
              {canInlineAssign && (
                <button type="submit" className="btn sm info" disabled={saving}>
                  {saving ? 'Đang cập nhật...' : isConfirmAssignStatus ? '✓ Xác nhận & Gán Khoang + KTV' : '✓ Xác nhận Gán Khoang & KTV'}
                </button>
              )}
              <button type="button" className="btn sm ghost" onClick={() => navigate('/dispatch')}>
                Mở Bảng lịch Gantt Khoang →
              </button>
            </div>
          </form>

          <div className="card">
            <h3 className="card-title" style={{ marginBottom: 12 }}>Tình trạng Khoang Sẵn sàng ({bays.filter(b => b.active && b.maintenanceStatus === 'Ready').length}/{bays.length})</h3>
            <div className="table-wrap" data-no-row-detail="true">
              <table>
                <thead><tr><th>Mã khoang</th><th>Tên khoang</th><th>Loại</th><th>Trạng thái</th></tr></thead>
                <tbody>
                  {bays.slice(0, 8).map(b => (
                    <tr key={b.code} style={{ background: b.code === detail.bayCode ? '#eff6ff' : undefined }}>
                      <td className="mono"><strong>{b.code}</strong></td>
                      <td>{b.name}</td>
                      <td>{b.bayType}</td>
                      <td><span className={`badge ${b.maintenanceStatus === 'Ready' ? 'success' : 'warning'}`}>{b.maintenanceStatus}</span></td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>
        </div>
      )}

      {tab === 'audit' && (
        <div style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
          <div className="card">
            <h3 className="card-title" style={{ marginBottom: 10 }}>Kiểm tra Chiến dịch Triệu hồi (VIN Recall Check)</h3>
            {matchedVehicle ? (
              <div className="mb-kv-grid">
                <div><div className="muted">Số khung VIN</div><strong className="mono">{matchedVehicle.vin || detail.vin}</strong></div>
                <div><div className="muted">Dòng xe / Đời xe</div><strong>{matchedVehicle.model || 'Hyundai'} ({matchedVehicle.modelYear || matchedVehicle.year || '—'})</strong></div>
                <div>
                  <div className="muted">Tình trạng Triệu hồi</div>
                  <span className={`badge ${(matchedVehicle.openRecallCount > 0 || matchedVehicle.activeRecallCode) ? 'danger' : 'success'}`}>
                    {matchedVehicle.openRecallCount > 0
                      ? `Có ${matchedVehicle.openRecallCount} triệu hồi cần xử lý`
                      : matchedVehicle.activeRecallCode
                        ? `Có triệu hồi ${matchedVehicle.activeRecallCode} cần xử lý`
                        : 'Không có triệu hồi đang mở'}
                  </span>
                </div>
                <div>
                  <button type="button" className="btn sm ghost" onClick={() => navigate('/recall-booking')}>
                    Mở Màn hình Kiểm tra Triệu hồi →
                  </button>
                </div>
              </div>
            ) : (
              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 10 }}>
                <span className="muted">VIN <code>{detail.vin || 'chưa nhập'}</code> chưa có cảnh báo triệu hồi mở trong danh mục xe nội bộ.</span>
                <button type="button" className="btn sm ghost" onClick={() => navigate('/recall-booking')}>Kiểm tra danh mục Triệu hồi →</button>
              </div>
            )}
          </div>

          <div className="card">
            <h3 className="card-title" style={{ marginBottom: 12 }}>Nhật ký Kiểm toán &amp; Chuyển Trạng thái ({(detail.auditLogs || []).length})</h3>
            <div className="table-wrap" data-no-row-detail="true">
              <table>
                <thead><tr><th>Thời điểm</th><th>Hành động</th><th>Chuyển trạng thái</th><th>Người thực hiện</th><th>Chi tiết</th></tr></thead>
                <tbody>
                  {(detail.auditLogs || []).length === 0 && (
                    <tr><td colSpan={5} className="muted">Chưa có nhật ký kiểm toán nào.</td></tr>
                  )}
                  {(detail.auditLogs || []).map((l) => (
                    <tr key={l.id}>
                      <td className="tnum">{fmtDT(l.createdAt)}</td>
                      <td><strong>{l.action}</strong></td>
                      <td><span className="muted">{l.fromStatus || '—'}</span> → <strong>{l.toStatus || '—'}</strong></td>
                      <td>{l.actor}</td>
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
