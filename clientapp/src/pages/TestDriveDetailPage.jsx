import React, { useCallback, useEffect, useMemo, useState } from 'react';
import { useLocation, useNavigate, useParams, useSearchParams } from 'react-router-dom';
import { api, exportTable, fmtDT } from '../api';
import { Icon } from '../components/UiKit';
import { useVinaPageExport } from '../vinacore-ui';

const TD_STATUS_META = {
  Scheduled: { label: 'Đã đặt', cls: 'info' },
  Confirmed: { label: 'Đã xác nhận', cls: 'primary' },
  InProgress: { label: 'Đang lái thử', cls: 'warning' },
  Completed: { label: 'Hoàn tất', cls: 'success' },
  Cancelled: { label: 'Đã hủy', cls: 'secondary' },
  NoShow: { label: 'Không đến (No-Show)', cls: 'danger' }
};

const TD_STEPS = [
  { key: 'Scheduled', label: '1. Đã đặt lịch' },
  { key: 'Confirmed', label: '2. Đã xác nhận KYC' },
  { key: 'InProgress', label: '3. Đang lái thử' },
  { key: 'Completed', label: '4. Trả xe & Hoàn tất' }
];

const ROUTE_PRESETS = [
  'Tuyến chuẩn 12 km (Đô thị + Đại lộ)',
  'Tuyến thử cảm giác lái 18 km (Đường trường + Vòng cua)',
  'Tuyến thử xe điện EV 10 km (Đô thị + Tái tạo năng lượng)',
  'Tuyến ngắn 6 km (Quanh khu vực Showroom)'
];

export default function TestDriveDetailPage({ onToast, refreshKey, onSaved }) {
  const { id } = useParams();
  const navigate = useNavigate();
  const location = useLocation();
  const [searchParams] = useSearchParams();

  const initialTab = searchParams.get('tab') || 'overview';
  const initialBooking = location.state?.booking || null;

  const [tab, setTab] = useState(initialTab);
  const [loading, setLoading] = useState(!initialBooking);
  const [saving, setSaving] = useState(false);
  const [booking, setBooking] = useState(initialBooking);
  const [vehicles, setVehicles] = useState([]);
  const [allBookings, setAllBookings] = useState([]);
  const [customerKyc, setCustomerKyc] = useState(null);
  const [auditLogs, setAuditLogs] = useState([]);

  const [startOdo, setStartOdo] = useState(() => (initialBooking?.startOdoKm != null ? String(initialBooking.startOdoKm) : ''));
  const [endOdo, setEndOdo] = useState(() => (initialBooking?.endOdoKm != null ? String(initialBooking.endOdoKm) : ''));
  const [feedbackRating, setFeedbackRating] = useState(() => Number(initialBooking?.feedbackRating || 5));
  const [actionNote, setActionNote] = useState(() => initialBooking?.note || '');
  const [routePreset, setRoutePreset] = useState(ROUTE_PRESETS[0]);
  const [checklist, setChecklist] = useState({
    gplxVerified: true,
    waiverSigned: true,
    exteriorChecked: true,
    fuelBatteryChecked: true,
    safetyBriefed: true,
    returnInspected: false
  });

  const decodedId = useMemo(() => decodeURIComponent(id || ''), [id]);

  const loadData = useCallback(async () => {
    setLoading(true);
    try {
      const [vRes, qRes] = await Promise.all([
        api('/api/v1/test-drives/vehicles').catch(() => ({ items: [] })),
        api(`/api/v1/test-drives?q=${encodeURIComponent(decodedId)}&page=1&pageSize=50`).catch(() => ({ items: [] }))
      ]);
      const vItems = vRes.items || [];
      setVehicles(vItems);

      let list = qRes.items || [];
      let found = list.find(
        (x) =>
          String(x.code || '').toLowerCase() === decodedId.toLowerCase() ||
          String(x.id) === decodedId
      );

      if (!found) {
        const allRes = await api('/api/v1/test-drives?page=1&pageSize=50').catch(() => ({ items: [] }));
        list = allRes.items || [];
        found = list.find(
          (x) =>
            String(x.code || '').toLowerCase() === decodedId.toLowerCase() ||
            String(x.id) === decodedId
        );
      }

      setAllBookings(list);
      setBooking(found || null);

      if (found) {
        const matchedVeh = vItems.find((v) => v.code === found.vehicleCode);
        const baseStartOdo = found.startOdoKm ?? matchedVeh?.odoKm ?? 0;
        setStartOdo(String(baseStartOdo));
        setEndOdo(found.endOdoKm != null ? String(found.endOdoKm) : String(baseStartOdo + 12));
        setFeedbackRating(Number(found.feedbackRating || 5));
        setActionNote(found.note || '');
        if (found.status === 'Completed') {
          setChecklist((prev) => ({ ...prev, returnInspected: true }));
        }

        const [custRes, audRes, fleetRes] = await Promise.all([
          found.phone ? api(`/api/v1/masters/customers?q=${encodeURIComponent(found.phone)}&page=1&pageSize=15`).catch(() => ({ items: [] })) : Promise.resolve({ items: [] }),
          api(`/api/v1/audit-logs?entityCode=${encodeURIComponent(found.code)}&page=1&pageSize=25`).catch(() => ({ items: [] })),
          api('/api/v1/test-drives?page=1&pageSize=50').catch(() => ({ items: list }))
        ]);

        const custItems = custRes.items || [];
        const matchedCust = custItems.find((c) => c.phone === found.phone) || custItems[0] || null;
        setCustomerKyc(matchedCust);
        setAuditLogs(audRes.items || []);
        setAllBookings(fleetRes.items || list);
      } else {
        setCustomerKyc(null);
        setAuditLogs([]);
      }
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast?.(false, err.message);
    } finally {
      setLoading(false);
    }
  }, [decodedId, onToast]);

  useEffect(() => {
    loadData();
  }, [loadData, refreshKey]);

  const vehicle = useMemo(() => {
    if (!booking) return null;
    return vehicles.find((v) => v.code === booking.vehicleCode) || null;
  }, [booking, vehicles]);

  const durationMinutes = useMemo(() => {
    if (!booking?.startAt || !booking?.endAt) return 60;
    const diff = Math.round((new Date(booking.endAt).getTime() - new Date(booking.startAt).getTime()) / 60000);
    return diff > 0 ? diff : 60;
  }, [booking]);

  const distanceKm = useMemo(() => {
    if (!booking || booking.startOdoKm == null || booking.endOdoKm == null) return null;
    return Math.max(0, Number(booking.endOdoKm) - Number(booking.startOdoKm));
  }, [booking]);

  const sameVehicleBookings = useMemo(() => {
    if (!booking) return [];
    const dayKey = String(booking.startAt || '').slice(0, 10);
    return (allBookings || []).filter(
      (b) => b.vehicleCode === booking.vehicleCode && String(b.startAt || '').slice(0, 10) === dayKey
    );
  }, [allBookings, booking]);

  const checklistDoneCount = useMemo(
    () => Object.values(checklist).filter(Boolean).length,
    [checklist]
  );

  useVinaPageExport(
    booking
      ? {
          title: `Hồ sơ Lái thử ${booking.code}`,
          onExportExcel: () =>
            exportTable(
              'xlsx',
              `Hồ sơ Lái thử ${booking.code} — ${booking.customerName}`,
              ['Hạng mục', 'Thông tin'],
              [
                ['Mã lịch lái thử', booking.code],
                ['Trạng thái', TD_STATUS_META[booking.status]?.label || booking.status],
                ['Khách hàng / SĐT', `${booking.customerName} · ${booking.phone}`],
                ['Số GPLX', booking.driverLicenseNo || 'Kiểm tra tại quầy'],
                ['Xe Demo / Model', `${booking.vehicleCode} — ${booking.model}${vehicle?.plate ? ` (${vehicle.plate})` : ''}`],
                ['Chi nhánh / Tư vấn', `${booking.dealerCode} / ${booking.advisorName || '—'}`],
                ['Khung giờ lái thử', `${fmtDT(booking.startAt)} → ${fmtDT(booking.endAt)} (${durationMinutes} phút)`],
                ['ODO đi → về', `${booking.startOdoKm ?? '—'} → ${booking.endOdoKm ?? '—'} km`],
                ['Đánh giá khách hàng', booking.feedbackRating ? `${booking.feedbackRating} / 5 sao` : 'Chưa đánh giá'],
                ['Ghi chú', booking.note || '—']
              ],
              `lai-thu-${booking.code}`
            ),
          onExportPdf: () =>
            exportTable(
              'pdf',
              `Hồ sơ Lái thử ${booking.code} — ${booking.customerName}`,
              ['Hạng mục', 'Thông tin'],
              [
                ['Mã lịch lái thử', booking.code],
                ['Trạng thái', TD_STATUS_META[booking.status]?.label || booking.status],
                ['Khách hàng / SĐT', `${booking.customerName} · ${booking.phone}`],
                ['Số GPLX', booking.driverLicenseNo || 'Kiểm tra tại quầy'],
                ['Xe Demo / Model', `${booking.vehicleCode} — ${booking.model}${vehicle?.plate ? ` (${vehicle.plate})` : ''}`],
                ['Chi nhánh / Tư vấn', `${booking.dealerCode} / ${booking.advisorName || '—'}`],
                ['Khung giờ lái thử', `${fmtDT(booking.startAt)} → ${fmtDT(booking.endAt)} (${durationMinutes} phút)`],
                ['ODO đi → về', `${booking.startOdoKm ?? '—'} → ${booking.endOdoKm ?? '—'} km`],
                ['Đánh giá khách hàng', booking.feedbackRating ? `${booking.feedbackRating} / 5 sao` : 'Chưa đánh giá'],
                ['Ghi chú', booking.note || '—']
              ],
              `lai-thu-${booking.code}`
            )
        }
      : null,
    [booking, vehicle, durationMinutes]
  );

  const runAction = async (action) => {
    if (!booking) return;
    let body = {};
    if (action === 'start') {
      const odoVal = Number(startOdo || booking.startOdoKm || vehicle?.odoKm || 0);
      body = { odoKm: odoVal, note: actionNote || `Bàn giao xe theo ${routePreset}` };
    } else if (action === 'complete') {
      const endVal = Number(endOdo || 0);
      const baseStart = Number(booking.startOdoKm ?? startOdo ?? 0);
      if (endVal < baseStart) {
        onToast?.(false, `ODO trả xe (${endVal} km) không được nhỏ hơn ODO lúc xuất xe (${baseStart} km).`);
        return;
      }
      body = {
        odoKm: endVal,
        feedbackRating: Number(feedbackRating || 5),
        note: actionNote || `Hoàn tất lái thử · ${routePreset}`
      };
    } else if (action === 'cancel' || action === 'noshow') {
      body = { note: actionNote || (action === 'noshow' ? 'Khách không đến (No-Show)' : 'Hủy lịch lái thử') };
    } else if (action === 'confirm') {
      body = { note: actionNote || 'Đã xác nhận KYC & GPLX khách hàng' };
    }

    setSaving(true);
    try {
      await api(`/api/v1/test-drives/${encodeURIComponent(booking.code)}/${action}`, {
        method: 'POST',
        body
      });
      const labels = {
        confirm: `Đã xác nhận lịch lái thử ${booking.code}`,
        start: `Đã bàn giao xe ${booking.vehicleCode} cho khách ${booking.customerName}`,
        complete: `Đã hoàn tất & nhận lại xe lái thử ${booking.code}`,
        cancel: `Đã hủy lịch lái thử ${booking.code}`,
        noshow: `Đã đánh dấu No-Show lịch lái thử ${booking.code}`
      };
      onToast?.(true, labels[action] || `Đã cập nhật ${booking.code}`);
      await loadData();
      onSaved?.();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast?.(false, err.message);
    } finally {
      setSaving(false);
    }
  };

  if (loading && !booking) {
    return (
      <div className="mb-fp-page" data-no-row-detail="true">
        <div className="card"><div className="muted">Đang tải hồ sơ Lái thử {decodedId}...</div></div>
      </div>
    );
  }

  if (!booking) {
    return (
      <div className="mb-fp-page" data-no-row-detail="true">
        <div className="card">
          <h3 style={{ marginTop: 0 }}>Không tìm thấy Lịch lái thử {decodedId}</h3>
          <p className="muted">Bản ghi có thể đã bị xóa hoặc mã lịch lái thử không hợp lệ.</p>
          <button type="button" className="btn sm ghost" onClick={() => navigate('/test-drives')}>
            ← Quay lại Danh sách Xe Lái thử
          </button>
        </div>
      </div>
    );
  }

  const statusMeta = TD_STATUS_META[booking.status] || { label: booking.status, cls: 'secondary' };
  const activeStepIdx = TD_STEPS.findIndex((s) => s.key === booking.status);

  return (
    <div className="mb-fp-page" data-no-row-detail="true">
      <div className="card">
        <div className="mb-fp-head-top">
          <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
            <button type="button" className="btn sm ghost" onClick={() => navigate('/test-drives')}>
              ← Danh sách Xe Lái thử
            </button>
            <span className="badge primary mono">{booking.code}</span>
            <span className={`badge ${statusMeta.cls}`}>{statusMeta.label}</span>
            <span className="badge secondary">{booking.dealerCode} · {booking.vehicleCode}</span>
            {vehicle?.plate && <span className="badge info mono">{vehicle.plate}</span>}
          </div>
          <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap' }}>
            {booking.status === 'Scheduled' && (
              <button type="button" className="btn sm info" disabled={saving} onClick={() => runAction('confirm')}>
                Xác nhận KYC
              </button>
            )}
            {(booking.status === 'Scheduled' || booking.status === 'Confirmed') && (
              <button type="button" className="btn sm" disabled={saving} onClick={() => runAction('start')}>
                Giao xe (Start Drive)
              </button>
            )}
            {(booking.status === 'Confirmed' || booking.status === 'InProgress') && (
              <button type="button" className="btn sm success" disabled={saving} onClick={() => runAction('complete')}>
                Trả xe &amp; Hoàn tất
              </button>
            )}
            {(booking.status === 'Scheduled' || booking.status === 'Confirmed') && (
              <>
                <button type="button" className="btn sm warning" disabled={saving} onClick={() => runAction('noshow')}>
                  No-Show
                </button>
                <button type="button" className="btn sm danger" disabled={saving} onClick={() => runAction('cancel')}>
                  Hủy lịch
                </button>
              </>
            )}
          </div>
        </div>

        <h2 style={{ margin: '10px 0 4px', fontSize: 21 }}>
          {booking.customerName} — {booking.model} ({booking.vehicleCode})
        </h2>
        <div className="muted" style={{ marginBottom: 12 }}>
          SĐT: <strong className="mono">{booking.phone}</strong> · GPLX: <strong className="mono">{booking.driverLicenseNo || 'Kiểm tra tại quầy'}</strong> · Tư vấn: <strong>{booking.advisorName || '—'}</strong> · Khung giờ: <strong>{fmtDT(booking.startAt)} → {fmtDT(booking.endAt)}</strong>
        </div>

        <div className="stepper">
          {booking.status === 'Cancelled' || booking.status === 'NoShow' ? (
            <span className={`badge ${statusMeta.cls}`}>{statusMeta.label}</span>
          ) : (
            TD_STEPS.map((step, idx) => {
              const cls = idx < activeStepIdx ? 'done' : idx === activeStepIdx ? 'active' : '';
              return <span key={step.key} className={`step-chip ${cls}`}>{step.label}</span>;
            })
          )}
        </div>
      </div>

      <div className="mb-fp-kpis">
        <div className="mb-fp-kpi">
          <span className="muted">Xe Demo &amp; Biển số</span>
          <strong className="mono" style={{ fontSize: 18 }}>{booking.vehicleCode}</strong>
          <span className="muted">{booking.model} · {vehicle?.plate || '—'} ({vehicle?.fuelType || 'Demo'})</span>
        </div>
        <div className="mb-fp-kpi">
          <span className="muted">Khung giờ &amp; Thời lượng</span>
          <strong className="tnum" style={{ fontSize: 18 }}>{durationMinutes} phút</strong>
          <span className="muted">{fmtDT(booking.startAt)} → {fmtDT(booking.endAt)}</span>
        </div>
        <div className="mb-fp-kpi">
          <span className="muted">Đồng hồ ODO &amp; Quãng đường</span>
          <strong className="tnum" style={{ fontSize: 18 }}>
            {booking.startOdoKm != null ? Number(booking.startOdoKm).toLocaleString('vi-VN') : '—'} → {booking.endOdoKm != null ? Number(booking.endOdoKm).toLocaleString('vi-VN') : '—'} km
          </strong>
          <span className="muted">{distanceKm != null ? `Đã chạy ${distanceKm.toLocaleString('vi-VN')} km` : `ODO xe hiện tại: ${Number(vehicle?.odoKm || 0).toLocaleString('vi-VN')} km`}</span>
        </div>
        <div className="mb-fp-kpi">
          <span className="muted">Checklist &amp; Đánh giá KH</span>
          <strong className="tnum" style={{ fontSize: 18 }}>
            {booking.feedbackRating ? `★ ${booking.feedbackRating} / 5` : `${checklistDoneCount}/6 hạng mục`}
          </strong>
          <span className="muted">GPLX: {booking.driverLicenseNo || 'Chờ đối chiếu bản gốc'}</span>
        </div>
      </div>

      <div className="mb-fp-tabs">
        {[
          { k: 'overview', l: '1. Hồ sơ Khách hàng KYC & Xe Demo' },
          { k: 'handover', l: '2. Bàn giao ODO, Lộ trình & Checklist' },
          { k: 'schedule', l: `3. Lịch sử Xe & Nhật ký (${sameVehicleBookings.length})` }
        ].map((t) => (
          <button key={t.k} type="button" className={`mb-fp-tab ${tab === t.k ? 'active' : ''}`} onClick={() => setTab(t.k)}>
            {t.l}
          </button>
        ))}
      </div>

      {tab === 'overview' && (
        <div className="mb-fp-grid-2">
          <div className="card">
            <h3 className="card-title" style={{ marginBottom: 12 }}>Thông tin Khách hàng &amp; Xác minh KYC / GPLX</h3>
            <div className="mb-kv-grid">
              <div><div className="muted">Họ tên khách hàng</div><strong>{booking.customerName}</strong></div>
              <div><div className="muted">Số điện thoại</div><strong className="mono">{booking.phone}</strong></div>
              <div><div className="muted">Số GPLX (Hạng B1/B2+)</div><strong className="mono">{booking.driverLicenseNo || 'Kiểm tra bản gốc tại quầy'}</strong></div>
              <div><div className="muted">Tư vấn bán hàng / CVDV</div><strong>{booking.advisorName || 'TVBH Showroom'}</strong></div>
              <div><div className="muted">Mã KH hệ thống (CRM)</div><strong className="mono">{customerKyc?.customerCode || 'Khách mới / Chưa đồng bộ'}</strong></div>
              <div>
                <div className="muted">Phân hạng &amp; Đồng thuận NĐ 13</div>
                <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap', marginTop: 2 }}>
                  <span className="badge info">{customerKyc?.tier || 'Standard'}</span>
                  <span className={`badge ${customerKyc?.consentAccepted !== false ? 'success' : 'warning'}`}>
                    {customerKyc?.consentAccepted !== false ? 'Đã đồng thuận NĐ 13' : 'Chưa ký NĐ 13'}
                  </span>
                </div>
              </div>
              {customerKyc?.email && (
                <div><div className="muted">Email</div><strong>{customerKyc.email}</strong></div>
              )}
              {customerKyc && (
                <div><div className="muted">Lịch sử hủy / No-Show</div><strong className="tnum">{customerKyc.cancelCount || 0} hủy · {customerKyc.noShowCount || 0} No-Show</strong></div>
              )}
              <div style={{ gridColumn: '1 / -1' }}>
                <div className="muted">Ghi chú hồ sơ lái thử</div>
                <div style={{ marginTop: 4, padding: 10, borderRadius: 8, background: '#f8fafc', border: '1px solid var(--border)' }}>
                  {booking.note || 'Chưa có ghi chú bổ sung.'}
                </div>
              </div>
            </div>
          </div>

          <div className="card">
            <h3 className="card-title" style={{ marginBottom: 12 }}>Thông số Xe Demo &amp; Khung giờ đã đặt</h3>
            <div className="mb-kv-grid">
              <div><div className="muted">Mã xe Demo</div><strong className="mono">{booking.vehicleCode}</strong></div>
              <div>
                <div className="muted">Trạng thái đội xe</div>
                <div>
                  <span className={`badge ${vehicle?.status === 'Ready' ? 'success' : vehicle?.status === 'OnDrive' ? 'warning' : 'danger'}`}>
                    {vehicle?.status || 'Ready'}
                  </span>
                </div>
              </div>
              <div><div className="muted">Dòng xe / Phiên bản</div><strong>{booking.model} {vehicle?.specName ? `· ${vehicle.specName}` : ''}</strong></div>
              <div><div className="muted">Biển số đăng ký</div><strong className="mono">{vehicle?.plate || '—'}</strong></div>
              <div><div className="muted">Nhiên liệu / Màu sắc</div><strong>{vehicle?.fuelType || '—'} · {vehicle?.color || '—'}</strong></div>
              <div><div className="muted">Chi nhánh quản lý</div><strong>{booking.dealerCode}</strong></div>
              <div><div className="muted">Thời gian bắt đầu</div><strong className="tnum">{fmtDT(booking.startAt)}</strong></div>
              <div><div className="muted">Thời gian kết thúc dự kiến</div><strong className="tnum">{fmtDT(booking.endAt)}</strong></div>
              <div><div className="muted">ODO hiện tại trên xe</div><strong className="tnum">{Number(vehicle?.odoKm || booking.startOdoKm || 0).toLocaleString('vi-VN')} km</strong></div>
              <div><div className="muted">Thời điểm tạo lịch</div><strong className="tnum">{fmtDT(booking.createdAt)}</strong></div>
            </div>
          </div>
        </div>
      )}

      {tab === 'handover' && (
        <div className="mb-fp-grid-2">
          <div className="card">
            <h3 className="card-title" style={{ marginBottom: 12 }}>Checklist An toàn &amp; Bàn giao Xe Lái thử ({checklistDoneCount}/6)</h3>
            <div style={{ display: 'flex', flexDirection: 'column', gap: 10 }}>
              {[
                { key: 'gplxVerified', label: '1. Đã đối chiếu GPLX bản gốc còn hiệu lực (tối thiểu hạng B1/B2)' },
                { key: 'waiverSigned', label: '2. Khách hàng đã ký Biên bản bàn giao & Cam kết an toàn lái thử' },
                { key: 'exteriorChecked', label: '3. Đã kiểm tra thân vỏ, gương, đèn, áp suất lốp trước khi xuất xưởng' },
                { key: 'fuelBatteryChecked', label: '4. Đã kiểm tra mức nhiên liệu / dung lượng pin EV (> 40%)' },
                { key: 'safetyBriefed', label: '5. TVBH đã hướng dẫn thao tác cần số, phanh tay điện tử & ADAS' },
                { key: 'returnInspected', label: '6. Đã nghiệm thu hiện trạng xe & đối chiếu ODO khi khách trả xe' }
              ].map((item) => (
                <label
                  key={item.key}
                  style={{
                    display: 'flex', alignItems: 'center', gap: 10, padding: '9px 11px',
                    borderRadius: 8, border: '1px solid var(--border)',
                    background: checklist[item.key] ? 'var(--ok-bg)' : '#f8fafc', cursor: 'pointer', margin: 0
                  }}
                >
                  <input
                    type="checkbox"
                    checked={checklist[item.key]}
                    onChange={(e) => setChecklist((prev) => ({ ...prev, [item.key]: e.target.checked }))}
                  />
                  <span style={{ fontSize: 13 }}>{item.label}</span>
                </label>
              ))}
            </div>
            <div style={{ marginTop: 14 }}>
              <label>Lộ trình lái thử tiêu chuẩn</label>
              <select value={routePreset} onChange={(e) => setRoutePreset(e.target.value)}>
                {ROUTE_PRESETS.map((r) => <option key={r} value={r}>{r}</option>)}
              </select>
            </div>
          </div>

          <div className="card">
            <h3 className="card-title" style={{ marginBottom: 12 }}>Ghi nhận ODO Giao/Trả xe &amp; Cập nhật Trạng thái</h3>
            <div className="form-grid">
              <div>
                <label>ODO lúc giao xe (km)</label>
                <input
                  type="number"
                  min="0"
                  value={startOdo}
                  onChange={(e) => setStartOdo(e.target.value)}
                  disabled={booking.status === 'Completed' || booking.status === 'Cancelled' || booking.status === 'NoShow'}
                />
              </div>
              <div>
                <label>ODO lúc trả xe (km)</label>
                <input
                  type="number"
                  min={Number(startOdo || 0)}
                  value={endOdo}
                  onChange={(e) => setEndOdo(e.target.value)}
                  disabled={booking.status === 'Completed' || booking.status === 'Cancelled' || booking.status === 'NoShow'}
                />
              </div>
              <div>
                <label>Đánh giá trải nghiệm của khách (1–5 sao)</label>
                <select
                  value={feedbackRating}
                  onChange={(e) => setFeedbackRating(Number(e.target.value))}
                  disabled={booking.status === 'Completed' || booking.status === 'Cancelled' || booking.status === 'NoShow'}
                >
                  <option value={5}>★★★★★ 5 sao — Rất hài lòng</option>
                  <option value={4}>★★★★☆ 4 sao — Hài lòng</option>
                  <option value={3}>★★★☆☆ 3 sao — Bình thường</option>
                  <option value={2}>★★☆☆☆ 2 sao — Chưa đạt kỳ vọng</option>
                  <option value={1}>★☆☆☆☆ 1 sao — Không hài lòng</option>
                </select>
              </div>
              <div>
                <label>Quãng đường dự kiến (km)</label>
                <input
                  readOnly
                  value={`${Math.max(0, Number(endOdo || 0) - Number(startOdo || 0)).toLocaleString('vi-VN')} km`}
                />
              </div>
              <div style={{ gridColumn: '1 / -1' }}>
                <label>Ghi chú biên bản bàn giao / phản hồi khách hàng</label>
                <textarea
                  rows={3}
                  value={actionNote}
                  onChange={(e) => setActionNote(e.target.value)}
                  placeholder="Ghi nhận tình trạng xe, cảm nhận khách hàng, nhu cầu báo giá mua xe..."
                />
              </div>
            </div>

            <div style={{ marginTop: 14, display: 'flex', gap: 8, flexWrap: 'wrap' }}>
              {booking.status === 'Scheduled' && (
                <button type="button" className="btn sm info" disabled={saving} onClick={() => runAction('confirm')}>
                  Xác nhận lịch hẹn
                </button>
              )}
              {(booking.status === 'Scheduled' || booking.status === 'Confirmed') && (
                <button type="button" className="btn sm" disabled={saving} onClick={() => runAction('start')}>
                  <Icon name="car" size={14} /> Bàn giao xe &amp; Bắt đầu lái thử
                </button>
              )}
              {(booking.status === 'Confirmed' || booking.status === 'InProgress') && (
                <button type="button" className="btn sm success" disabled={saving} onClick={() => runAction('complete')}>
                  ✓ Nhận lại xe &amp; Chốt ODO hoàn tất
                </button>
              )}
              {(booking.status === 'Scheduled' || booking.status === 'Confirmed') && (
                <>
                  <button type="button" className="btn sm warning" disabled={saving} onClick={() => runAction('noshow')}>
                    Đánh dấu No-Show
                  </button>
                  <button type="button" className="btn sm danger" disabled={saving} onClick={() => runAction('cancel')}>
                    Hủy lịch lái thử
                  </button>
                </>
              )}
              {(booking.status === 'Completed' || booking.status === 'Cancelled' || booking.status === 'NoShow') && (
                <span className="muted">Lịch lái thử đã kết thúc ở trạng thái <strong>{statusMeta.label}</strong>.</span>
              )}
            </div>
          </div>
        </div>
      )}

      {tab === 'schedule' && (
        <div style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
          <div className="card">
            <h3 className="card-title" style={{ marginBottom: 12 }}>
              Lịch chạy trong ngày của xe {booking.vehicleCode} ({sameVehicleBookings.length} lượt)
            </h3>
            <div className="table-wrap" data-no-row-detail="true">
              <table>
                <thead>
                  <tr>
                    <th>Mã lịch</th>
                    <th>Khách hàng / SĐT</th>
                    <th>Khung giờ</th>
                    <th>Tư vấn</th>
                    <th>ODO</th>
                    <th>Trạng thái</th>
                  </tr>
                </thead>
                <tbody>
                  {sameVehicleBookings.length === 0 && (
                    <tr><td colSpan={6} className="muted">Không có lượt lái thử nào khác trong ngày.</td></tr>
                  )}
                  {sameVehicleBookings.map((sb) => {
                    const st = TD_STATUS_META[sb.status] || { label: sb.status, cls: 'secondary' };
                    return (
                      <tr
                        key={sb.code}
                        data-no-row-detail="true"
                        onClick={() => navigate(`/test-drives/${encodeURIComponent(sb.code)}`, { state: { booking: sb } })}
                        style={{ cursor: 'pointer', background: sb.code === booking.code ? '#eff6ff' : undefined }}
                      >
                        <td className="mono"><strong>{sb.code}</strong></td>
                        <td><strong>{sb.customerName}</strong><div className="muted mono">{sb.phone}</div></td>
                        <td className="tnum">{fmtDT(sb.startAt)} → {fmtDT(sb.endAt)}</td>
                        <td>{sb.advisorName || '—'}</td>
                        <td className="tnum">{sb.startOdoKm ?? '—'} → {sb.endOdoKm ?? '—'} km</td>
                        <td><span className={`badge ${st.cls}`}>{st.label}</span></td>
                      </tr>
                    );
                  })}
                </tbody>
              </table>
            </div>
          </div>

          <div className="card">
            <h3 className="card-title" style={{ marginBottom: 12 }}>Nhật ký Kiểm toán ({auditLogs.length})</h3>
            <div className="table-wrap" data-no-row-detail="true">
              <table>
                <thead><tr><th>Thời điểm</th><th>Hành động</th><th>Chuyển trạng thái</th><th>Người thực hiện</th><th>Chi tiết</th></tr></thead>
                <tbody>
                  {auditLogs.length === 0 && (
                    <tr><td colSpan={5} className="muted">Chưa ghi nhận nhật ký audit bổ sung cho {booking.code}. Lịch được tạo lúc {fmtDT(booking.createdAt)}.</td></tr>
                  )}
                  {auditLogs.map((l) => (
                    <tr key={l.id} data-no-row-detail="true">
                      <td className="tnum">{fmtDT(l.createdAt)}</td>
                      <td><strong>{l.action}</strong></td>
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
