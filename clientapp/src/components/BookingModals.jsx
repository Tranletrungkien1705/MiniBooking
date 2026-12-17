import React, { useEffect, useState } from 'react';
import { api, downloadExport, fmtDT, fmtMoney } from '../api';
import { Drawer, Modal, StatePipeline, StatusBadge } from './UiKit';

export function NewBookingModal({ onClose, onSaved, onToast, prefill = {} }) {
  const defTime = new Date(Date.now() + 2 * 3600000);
  const localIso = new Date(defTime.getTime() - defTime.getTimezoneOffset() * 60000).toISOString().slice(0, 16);

  const [dealers, setDealers] = useState([]);
  const [services, setServices] = useState([]);
  const [bays, setBays] = useState([]);
  const [advisors, setAdvisors] = useState([]);

  const [form, setForm] = useState({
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
  });
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    const safeFetch = (url, label) =>
      api(url).catch((err) => {
        console.warn(`[MiniBooking] Không tải được ${label}:`, err?.message || err);
        return { items: [], _err: err?.message };
      });
    Promise.all([
      safeFetch('/api/v1/masters/dealers?pageSize=50', 'chi nhánh'),
      safeFetch('/api/v1/masters/service-catalogs?pageSize=50', 'gói dịch vụ'),
      safeFetch('/api/bays?pageSize=50', 'khoang dịch vụ'),
      safeFetch('/api/v1/masters/advisors?pageSize=50', 'cố vấn dịch vụ')
    ]).then(([d, s, b, a]) => {
      setDealers(d.items || []);
      setServices(s.items || []);
      setBays(b.items || []);
      setAdvisors(a.items || []);
      const firstErr = [d, s, b, a].find((x) => x._err && x._err !== 'AUTH_REQUIRED')?._err;
      if (firstErr && onToast) onToast(false, `Không tải được đầy đủ danh mục đặt lịch: ${firstErr}`);
    });
  }, []);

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

  const submit = async (e) => {
    e.preventDefault();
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
      onToast(true, `Đã tạo lịch hẹn ${res.code}`);
      onSaved();
      onClose();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast(false, err.message);
    } finally {
      setSaving(false);
    }
  };

  return (
    <Modal
      title="Đặt lịch hẹn dịch vụ mới"
      wide
      onClose={onClose}
      footer={
        <>
          <button type="button" className="btn ghost" onClick={onClose}>Hủy</button>
          <button type="submit" form="newBookingForm" className="btn" disabled={saving}>
            {saving ? 'Đang lưu...' : 'Tạo lịch hẹn'}
          </button>
        </>
      }
    >
      <form id="newBookingForm" onSubmit={submit}>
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
            <label>Chi nhánh Xưởng</label>
            <select value={form.dealerCode} onChange={(e) => setForm({ ...form, dealerCode: e.target.value })}>
              {dealers.length === 0 && <option value="VN001">VN001 - Cầu Giấy</option>}
              {dealers.map((d) => <option key={d.code} value={d.code}>{d.code} — {d.name}</option>)}
            </select>
          </div>
          <div>
            <label>Gói dịch vụ chuẩn</label>
            <select value={form.serviceCode} onChange={(e) => onServiceChange(e.target.value)}>
              <option value="">-- Nhập tự do --</option>
              {services.length === 0 && <option value="BD-10K">BD-10K — Bảo dưỡng 10.000 km (60p)</option>}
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
            <label>Khoang dự kiến (kiểm tra trùng lịch)</label>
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
        <div style={{ display: 'flex', gap: 18, marginTop: 10, flexWrap: 'wrap' }}>
          <label style={{ display: 'inline-flex', alignItems: 'center', gap: 6, margin: 0 }}>
            <input type="checkbox" checked={form.isWalkIn} onChange={(e) => setForm({ ...form, isWalkIn: e.target.checked })} />
            Khách vãng lai (Walk-in)
          </label>
          <label style={{ display: 'inline-flex', alignItems: 'center', gap: 6, margin: 0 }}>
            <input type="checkbox" checked={form.consentAccepted} onChange={(e) => setForm({ ...form, consentAccepted: e.target.checked })} />
            Khách đồng ý xử lý dữ liệu cá nhân (NĐ 13/2023)
          </label>
        </div>
        <div style={{ marginTop: 10 }}>
          <label>Ghi chú yêu cầu tiếp nhận</label>
          <textarea rows={2} value={form.note} onChange={(e) => setForm({ ...form, note: e.target.value })} placeholder="Mô tả tình trạng xe, yêu cầu phụ tùng..." />
        </div>
      </form>
    </Modal>
  );
}

export function AppointmentActionModal({ appt, action, onClose, onSaved, onToast }) {
  const [bays, setBays] = useState([]);
  const [engineers, setEngineers] = useState([]);
  const [advisors, setAdvisors] = useState([]);
  const [reasons, setReasons] = useState([]);

  const [bayCode, setBayCode] = useState(appt.bayCode || '');
  const [engineer, setEngineer] = useState(appt.engineer || '');
  const [advisorName, setAdvisorName] = useState(appt.advisorName || '');
  const [roNo, setRoNo] = useState(appt.roNo || '');
  const [qcPassed, setQcPassed] = useState(true);
  const [actualCost, setActualCost] = useState(appt.actualCost ?? appt.estimatedCost ?? 0);
  const [actualMinutes, setActualMinutes] = useState(appt.actualMinutes ?? appt.estimatedMinutes ?? 60);
  const [odometer, setOdometer] = useState(appt.odometerAtBooking || '');
  const [newTime, setNewTime] = useState(() => {
    const d = new Date(appt.preferredAt);
    return new Date(d.getTime() - d.getTimezoneOffset() * 60000).toISOString().slice(0, 16);
  });
  const [reasonCode, setReasonCode] = useState('');
  const [reasonText, setReasonText] = useState('');
  const [noShow, setNoShow] = useState(false);
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    const safeFetch = (url, label) =>
      api(url).catch((err) => {
        console.warn(`[MiniBooking] Không tải được ${label}:`, err?.message || err);
        return { items: [], _err: err?.message };
      });
    Promise.all([
      safeFetch('/api/bays?pageSize=50', 'khoang dịch vụ'),
      safeFetch('/api/engineers?pageSize=50', 'kỹ thuật viên'),
      safeFetch('/api/v1/masters/advisors?pageSize=50', 'cố vấn dịch vụ'),
      safeFetch('/api/v1/masters/reason-codes?pageSize=50', 'mã lý do')
    ]).then(([b, e, a, r]) => {
      setBays(b.items || []);
      setEngineers(e.items || []);
      setAdvisors(a.items || []);
      setReasons(r.items || []);
      const firstErr = [b, e, a, r].find((x) => x._err && x._err !== 'AUTH_REQUIRED')?._err;
      if (firstErr && onToast) onToast(false, `Không tải được danh mục thao tác: ${firstErr}`);
    });
  }, []);

  const titleMap = {
    confirm: `Xác nhận lịch hẹn (SMS/ZNS) · ${appt.code}`,
    checkin: `Check-in & Mở RO · ${appt.code}`,
    assign: `Gán Khoang & Kỹ thuật viên · ${appt.code}`,
    qc: `Kiểm tra Chất lượng (QC) · ${appt.code}`,
    done: `Nghiệm thu & Hoàn tất · ${appt.code}`,
    reschedule: `Dời lịch hẹn · ${appt.code}`,
    cancel: `Hủy lịch / Đánh dấu No-Show · ${appt.code}`,
    reopen: `Mở lại lịch hẹn (Quản đốc) · ${appt.code}`
  };

  const submit = async (e) => {
    e.preventDefault();
    setBusy(true);
    try {
      if (action === 'confirm') {
        await api(`/api/appointments/${appt.code}/confirm`, { method: 'POST', body: { bayCode: bayCode || null, engineer: engineer || null, advisorName: advisorName || null } });
        onToast(true, `Đã xác nhận lịch ${appt.code} (SMS/ZNS)`);
      } else if (action === 'checkin') {
        await api(`/api/appointments/${appt.code}/checkin`, { method: 'POST', body: { roNo: roNo || null, bayCode: bayCode || null, advisorName: advisorName || null } });
        onToast(true, `Đã Check-in lịch ${appt.code}`);
      } else if (action === 'assign') {
        if (!bayCode || !engineer) throw new Error('Vui lòng chọn cả Khoang dịch vụ và Kỹ thuật viên.');
        await api(`/api/appointments/${appt.code}/assign`, { method: 'POST', body: { bayCode, engineer, advisorName: advisorName || null } });
        onToast(true, `Đã gán ${bayCode} + ${engineer} cho ${appt.code}`);
      } else if (action === 'qc') {
        await api(`/api/appointments/${appt.code}/quality-check`, { method: 'POST', body: { passed: qcPassed, note: reasonText || null } });
        onToast(true, qcPassed ? `Đã duyệt QC cho ${appt.code}` : `Đã trả lại KTV xử lý lại ${appt.code}`);
      } else if (action === 'done') {
        await api(`/api/appointments/${appt.code}/done`, {
          method: 'POST',
          body: { actualCost: Number(actualCost || 0), actualMinutes: Number(actualMinutes || 60), odometer: odometer ? Number(odometer) : null }
        });
        onToast(true, `Đã hoàn tất ${appt.code} & sinh nhắc bảo dưỡng kỳ tới + CSAT 72h`);
      } else if (action === 'reschedule') {
        await api(`/api/appointments/${appt.code}/reschedule`, {
          method: 'POST',
          body: { newPreferredAt: newTime, bayCode: bayCode || null, engineer: engineer || null, reasonCode: reasonCode || 'RESCH-CUST-REQ', reason: reasonText }
        });
        onToast(true, `Đã dời lịch ${appt.code}`);
      } else if (action === 'cancel') {
        const q = new URLSearchParams({
          noShow: String(noShow),
          reason: reasonText || (noShow ? 'Khách không đến quá giờ grace' : 'Khách yêu cầu hủy'),
          reasonCode: reasonCode || (noShow ? 'NOSHOW-TIMEOUT' : 'CAN-CUST-BUSY')
        });
        const res = await api(`/api/appointments/${appt.code}/cancel?${q}`, { method: 'POST' });
        const offered = res?.backfillOffered?.length || 0;
        onToast(true, offered > 0 ? `Đã cập nhật ${appt.code} & đề xuất slot trống cho ${offered} khách Waitlist!` : `Đã cập nhật trạng thái ${appt.code}`);
      } else if (action === 'reopen') {
        await api(`/api/appointments/${appt.code}/reopen`, { method: 'POST', body: { reason: reasonText || 'Mở lại theo duyệt Quản đốc' } });
        onToast(true, `Đã mở lại lịch ${appt.code}`);
      }
      onSaved();
      onClose();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast(false, err.message);
    } finally {
      setBusy(false);
    }
  };

  return (
    <Modal
      title={titleMap[action] || appt.code}
      onClose={onClose}
      footer={
        <>
          <button type="button" className="btn ghost" onClick={onClose}>Đóng</button>
          <button type="submit" form="actionApptForm" className={`btn ${action === 'cancel' ? 'danger' : ''}`} disabled={busy}>
            {busy ? 'Đang xử lý...' : 'Xác nhận thực hiện'}
          </button>
        </>
      }
    >
      <form id="actionApptForm" onSubmit={submit} style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
        <div className="muted">
          Khách: <strong>{appt.customerName}</strong> ({appt.phone}) · Xe: <strong>{appt.plate || '—'}</strong> · {appt.serviceType}
        </div>

        {(action === 'confirm' || action === 'checkin' || action === 'assign' || action === 'reschedule') && (
          <div className="form-grid">
            <div>
              <label>Khoang dịch vụ {action === 'assign' ? '*' : ''}</label>
              <select value={bayCode} onChange={(e) => setBayCode(e.target.value)} required={action === 'assign'}>
                <option value="">-- Chọn khoang --</option>
                {bays.filter((b) => b.active && b.maintenanceStatus === 'Ready').map((b) => (
                  <option key={b.code} value={b.code}>{b.code} — {b.name} ({b.bayType})</option>
                ))}
              </select>
            </div>
            {(action === 'confirm' || action === 'assign' || action === 'reschedule') && (
              <div>
                <label>Kỹ thuật viên {action === 'assign' ? '*' : ''}</label>
                <select value={engineer} onChange={(e) => setEngineer(e.target.value)} required={action === 'assign'}>
                  <option value="">-- Chọn KTV --</option>
                  {engineers.filter((x) => x.active).map((x) => (
                    <option key={x.code} value={x.name}>{x.code} — {x.name} ({x.skill})</option>
                  ))}
                </select>
              </div>
            )}
            {(action === 'confirm' || action === 'checkin' || action === 'assign') && (
              <div>
                <label>Cố vấn dịch vụ</label>
                <select value={advisorName} onChange={(e) => setAdvisorName(e.target.value)}>
                  <option value="">-- Giữ nguyên --</option>
                  {advisors.map((a) => <option key={a.code} value={a.fullName}>{a.fullName}</option>)}
                </select>
              </div>
            )}
            {action === 'checkin' && (
              <div>
                <label>Số Lệnh sửa chữa (RO)</label>
                <input value={roNo} onChange={(e) => setRoNo(e.target.value)} placeholder="Để trống sẽ tự sinh RO..." />
              </div>
            )}
            {action === 'reschedule' && (
              <div>
                <label>Thời gian hẹn mới *</label>
                <input type="datetime-local" required value={newTime} onChange={(e) => setNewTime(e.target.value)} />
              </div>
            )}
          </div>
        )}

        {action === 'qc' && (
          <div className="form-grid">
            <div>
              <label>Kết quả kiểm tra chất lượng (QC)</label>
              <select value={qcPassed ? 'pass' : 'fail'} onChange={(e) => setQcPassed(e.target.value === 'pass')}>
                <option value="pass">Đạt tiêu chuẩn QC (Chuyển kiểm tra xong)</option>
                <option value="fail">Chưa đạt — Trả lại KTV làm lại (Rework)</option>
              </select>
            </div>
            <div>
              <label>Ghi chú QC</label>
              <input value={reasonText} onChange={(e) => setReasonText(e.target.value)} placeholder="Kết quả chạy thử, lực xiết..." />
            </div>
          </div>
        )}

        {action === 'done' && (
          <div className="form-grid-3">
            <div>
              <label>Doanh thu thực tế (VND)</label>
              <input type="number" min="0" step="50000" value={actualCost} onChange={(e) => setActualCost(e.target.value)} />
            </div>
            <div>
              <label>Thời gian thực tế (phút)</label>
              <input type="number" min="15" value={actualMinutes} onChange={(e) => setActualMinutes(e.target.value)} />
            </div>
            <div>
              <label>Số Odo hiện tại (km)</label>
              <input type="number" min="0" value={odometer} onChange={(e) => setOdometer(e.target.value)} placeholder="15000" />
            </div>
          </div>
        )}

        {(action === 'cancel' || action === 'reschedule' || action === 'reopen') && (
          <>
            {action === 'cancel' && (
              <label style={{ display: 'inline-flex', alignItems: 'center', gap: 6 }}>
                <input type="checkbox" checked={noShow} onChange={(e) => setNoShow(e.target.checked)} />
                Đánh dấu Không đến (No-Show) thay vì Hủy lịch
              </label>
            )}
            {action !== 'reopen' && (
              <div>
                <label>Mã lý do chuẩn *</label>
                <select value={reasonCode} onChange={(e) => setReasonCode(e.target.value)}>
                  <option value="">-- Chọn mã lý do --</option>
                  {reasons.map((r) => <option key={r.code} value={r.code}>{r.code} — {r.name} ({r.faultAttribution})</option>)}
                </select>
              </div>
            )}
            <div>
              <label>Diễn giải chi tiết *</label>
              <textarea required rows={2} value={reasonText} onChange={(e) => setReasonText(e.target.value)} placeholder="Nhập lý do cụ thể..." />
            </div>
          </>
        )}
      </form>
    </Modal>
  );
}

export function AppointmentDetailDrawer({ code, onClose, onOpenAction, onReload, onToast }) {
  const [detail, setDetail] = useState(null);
  const [loading, setLoading] = useState(true);

  const load = async () => {
    setLoading(true);
    try {
      const d = await api(`/api/appointments/${code}`);
      setDetail(d);
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') onToast(false, e.message);
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => { load(); }, [code]);

  const stepQuick = async (url, label) => {
    try {
      await api(url, { method: 'POST', body: {} });
      onToast(true, label);
      await load();
      onReload();
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') onToast(false, e.message);
    }
  };

  return (
    <Drawer
      title={`Chi tiết lịch hẹn #${code}`}
      onClose={onClose}
      footer={
        detail && (
          <>
            <button
              type="button"
              className="btn ghost"
              onClick={() => downloadExport(`/api/v1/export/bookings/${detail.code}/slip.pdf`, `phieu-hen-${detail.code}.pdf`).catch((e) => onToast(false, e.message))}
            >
              In Phiếu hẹn (PDF)
            </button>
            <button type="button" className="btn gray" onClick={onClose}>Đóng</button>
          </>
        )
      }
    >
      {loading && <div className="muted">Đang tải chi tiết...</div>}
      {detail && (
        <div style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
          <div>
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 6 }}>
              <strong className="mono">{detail.code}</strong>
              <StatusBadge status={detail.status} />
            </div>
            <StatePipeline status={detail.status} />
          </div>

          <div className="card" style={{ marginBottom: 0, background: '#f8fafc' }}>
            <div className="form-grid">
              <div><div className="muted">Khách hàng</div><strong>{detail.customerName}</strong></div>
              <div><div className="muted">Số điện thoại</div><strong className="mono">{detail.phone}</strong></div>
              <div><div className="muted">Biển số / VIN</div><strong>{detail.plate || '—'} · <span className="mono">{detail.vin || '—'}</span></strong></div>
              <div><div className="muted">Dịch vụ</div><strong>{detail.serviceType}</strong></div>
              <div><div className="muted">Giờ hẹn → Dự kiến xong</div><strong>{fmtDT(detail.preferredAt)} → {fmtDT(detail.plannedEndAt)}</strong></div>
              <div><div className="muted">Khoang / KTV</div><strong>{detail.bayCode || 'Chưa gán'} / {detail.engineer || 'Chưa gán'}</strong></div>
              <div><div className="muted">Số RO / CVDV</div><strong>{detail.roNo || '—'} · {detail.advisorName || '—'}</strong></div>
              <div><div className="muted">Dự toán / Thực thu</div><strong>{fmtMoney(detail.estimatedCost)} / {fmtMoney(detail.actualCost ?? detail.estimatedCost)}</strong></div>
            </div>
          </div>

          <div style={{ display: 'flex', flexWrap: 'wrap', gap: 6 }}>
            {detail.status === 'Requested' && (
              <button type="button" className="btn sm info" onClick={() => onOpenAction(detail, 'confirm')}>Xác nhận (SMS/ZNS)</button>
            )}
            {(detail.status === 'Confirmed' || detail.status === 'Requested') && (
              <button type="button" className="btn sm" onClick={() => onOpenAction(detail, 'checkin')}>Check-in (Mở RO)</button>
            )}
            {(detail.status === 'CheckedIn' || detail.status === 'Confirmed') && (
              <button type="button" className="btn sm info" onClick={() => onOpenAction(detail, 'assign')}>Gán Khoang & KTV</button>
            )}
            {(detail.status === 'AssignedBayAndTech' || detail.status === 'CheckedIn') && (
              <button type="button" className="btn sm" onClick={() => stepQuick(`/api/appointments/${detail.code}/start-service`, `Đã đưa xe ${detail.code} vào khoang`)}>Bắt đầu sửa (InService)</button>
            )}
            {detail.status === 'InService' && (
              <button type="button" className="btn sm warning" onClick={() => onOpenAction(detail, 'qc')}>Kiểm tra QC</button>
            )}
            {(detail.status === 'QualityCheck' || detail.status === 'InService') && (
              <button type="button" className="btn sm info" onClick={() => stepQuick(`/api/appointments/${detail.code}/ready-pickup`, `${detail.code} đã sẵn sàng bàn giao`)}>Sẵn sàng giao xe</button>
            )}
            {['CheckedIn', 'AssignedBayAndTech', 'InService', 'QualityCheck', 'ReadyForPickup'].includes(detail.status) && (
              <button type="button" className="btn sm success" onClick={() => onOpenAction(detail, 'done')}>Hoàn tất (Completed)</button>
            )}
            {!['Done', 'Cancelled', 'NoShow', 'Rescheduled'].includes(detail.status) && (
              <>
                <button type="button" className="btn sm ghost" onClick={() => onOpenAction(detail, 'reschedule')}>Dời lịch</button>
                <button type="button" className="btn sm danger" onClick={() => onOpenAction(detail, 'cancel')}>Hủy / No-Show</button>
              </>
            )}
            {['Cancelled', 'NoShow', 'Done'].includes(detail.status) && (
              <button type="button" className="btn sm ghost" onClick={() => onOpenAction(detail, 'reopen')}>Mở lại (Quản đốc)</button>
            )}
          </div>

          {detail.note && (
            <div>
              <label>Ghi chú tiếp nhận</label>
              <div style={{ padding: 10, borderRadius: 8, background: '#f8fafc', border: '1px solid var(--border)' }}>{detail.note}</div>
            </div>
          )}

          <div>
            <label>Lịch sử kiểm toán & Chuyển trạng thái ({detail.auditLogs?.length || 0})</label>
            <div style={{ display: 'flex', flexDirection: 'column', gap: 6 }}>
              {(detail.auditLogs || []).map((l) => (
                <div key={l.id} style={{ padding: '8px 10px', borderRadius: 8, border: '1px solid var(--border)', fontSize: 12 }}>
                  <div style={{ display: 'flex', justifyContent: 'space-between' }}>
                    <strong>{l.action}</strong>
                    <span className="muted">{fmtDT(l.createdAt)}</span>
                  </div>
                  <div className="muted">{l.fromStatus || '—'} → {l.toStatus || '—'} · {l.actor}</div>
                  {l.detail && <div>{l.detail}</div>}
                </div>
              ))}
            </div>
          </div>
        </div>
      )}
    </Drawer>
  );
}
