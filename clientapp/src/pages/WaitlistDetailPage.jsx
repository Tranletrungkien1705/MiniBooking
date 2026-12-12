import React, { useCallback, useEffect, useMemo, useState } from 'react';
import { useLocation, useNavigate, useParams } from 'react-router-dom';
import { api, exportTable, fmtDate, fmtDT } from '../api';
import { StatusBadge } from '../components/UiKit';
import { useVinaPageExport } from '../vinacore-ui';

const WL_STEPS = [
  { key: 'Waiting', label: '1. Tiếp nhận Hàng chờ (Waiting)' },
  { key: 'Offered', label: '2. Đã mời nhận Slot (Offered)' },
  { key: 'Converted', label: '3. Đã chuyển thành Lịch hẹn (Converted)' }
];

const PRIORITY_META = {
  1: { label: 'Mức 1 — VIP / Khẩn cấp', cls: 'danger' },
  2: { label: 'Mức 2 — Tiêu chuẩn', cls: 'info' },
  3: { label: 'Mức 3 — Linh hoạt', cls: 'secondary' }
};

export default function WaitlistDetailPage({ onOpenDetail, onToast, refreshKey, onSaved }) {
  const { id } = useParams();
  const navigate = useNavigate();
  const location = useLocation();
  const decodedId = useMemo(() => decodeURIComponent(id || ''), [id]);

  const [tab, setTab] = useState('overview');
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);

  const [allWaitlist, setAllWaitlist] = useState([]);
  const [entry, setEntry] = useState(location.state?.waitlistItem || null);
  const [appt, setAppt] = useState(location.state?.appointment || null);
  const [bays, setBays] = useState([]);
  const [engineers, setEngineers] = useState([]);
  const [advisors, setAdvisors] = useState([]);
  const [slots, setSlots] = useState(null);
  const [customerKyc, setCustomerKyc] = useState(null);
  const [audits, setAudits] = useState([]);

  const [promoteForm, setPromoteForm] = useState(() => ({
    preferredAt: new Date(Date.now() + 3600000).toISOString().slice(0, 16),
    bayCode: '',
    engineer: '',
    advisorName: ''
  }));

  const [reschedForm, setReschedForm] = useState(() => ({
    newPreferredAt: new Date(Date.now() + 86400000).toISOString().slice(0, 10) + 'T09:00',
    bayCode: '',
    engineer: '',
    reason: 'Khách xác nhận dời lịch sang khung giờ mới'
  }));

  const [reopenReason, setReopenReason] = useState('Khách liên hệ quay lại đặt lịch mới');

  const loadData = useCallback(async () => {
    setLoading(true);
    try {
      const [wRes, bRes, eRes, advRes, audRes] = await Promise.all([
        api('/api/v1/waitlist?page=1&pageSize=50').catch(() => ({ items: [] })),
        api('/api/bays?pageSize=50').catch(() => ({ items: [] })),
        api('/api/engineers?pageSize=50').catch(() => ({ items: [] })),
        api('/api/v1/masters/advisors?pageSize=50').catch(() => ({ items: [] })),
        api('/api/v1/audit-logs?page=1&pageSize=50').catch(() => ({ items: [] }))
      ]);

      const wlItems = wRes.items || [];
      const bayItems = bRes.items || [];
      const engItems = eRes.items || [];
      const advItems = advRes.items || [];

      setAllWaitlist(wlItems);
      setBays(bayItems);
      setEngineers(engItems);
      setAdvisors(advItems);
      setAudits(audRes.items || []);

      const readyBay = bayItems.find((b) => b.active && b.maintenanceStatus === 'Ready');
      const activeEng = engItems.find((e) => e.active);
      const firstAdv = advItems[0];

      const matchedEntry = wlItems.find(
        (w) =>
          String(w.id) === decodedId ||
          String(w.code || '').toLowerCase() === decodedId.toLowerCase()
      );

      if (matchedEntry) {
        setEntry(matchedEntry);
        setAppt(null);

        const desiredDay = String(matchedEntry.desiredDate || new Date().toISOString()).slice(0, 10);
        const startHour = String(matchedEntry.desiredTimeRange || '09:00').slice(0, 5);
        const safeTime = /^\d{2}:\d{2}$/.test(startHour) ? startHour : '09:00';
        setPromoteForm({
          preferredAt: `${desiredDay}T${safeTime}`,
          bayCode: readyBay?.code || 'KHOANG-01',
          engineer: activeEng?.name || '',
          advisorName: firstAdv?.fullName || ''
        });

        const [slotsRes, custRes] = await Promise.all([
          api(`/api/slots?date=${encodeURIComponent(desiredDay)}&dealer=${encodeURIComponent(matchedEntry.dealerCode || 'VN001')}`).catch(() => null),
          matchedEntry.phone
            ? api(`/api/v1/masters/customers?q=${encodeURIComponent(matchedEntry.phone)}&page=1&pageSize=15`).catch(() => ({ items: [] }))
            : Promise.resolve({ items: [] })
        ]);
        setSlots(slotsRes);
        const cItems = custRes.items || [];
        setCustomerKyc(cItems.find((c) => c.phone === matchedEntry.phone) || cItems[0] || null);
      } else {
        setEntry(null);
        const apptRes = await api(`/api/appointments/${encodeURIComponent(decodedId)}`).catch(() => null);
        setAppt(apptRes);
        if (apptRes) {
          const todayYmd = new Date().toISOString().slice(0, 10);
          setReschedForm((prev) => ({
            ...prev,
            bayCode: apptRes.bayCode || readyBay?.code || '',
            engineer: apptRes.engineer || activeEng?.name || ''
          }));
          const [slotsRes, custRes] = await Promise.all([
            api(`/api/slots?date=${encodeURIComponent(todayYmd)}&dealer=${encodeURIComponent(apptRes.dealerCode || 'VN001')}`).catch(() => null),
            apptRes.phone
              ? api(`/api/v1/masters/customers?q=${encodeURIComponent(apptRes.phone)}&page=1&pageSize=15`).catch(() => ({ items: [] }))
              : Promise.resolve({ items: [] })
          ]);
          setSlots(slotsRes);
          const cItems = custRes.items || [];
          setCustomerKyc(cItems.find((c) => c.phone === apptRes.phone) || cItems[0] || null);
        } else {
          setSlots(null);
          setCustomerKyc(null);
        }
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

  const activeQueue = useMemo(() => {
    return (allWaitlist || [])
      .filter((w) => w.status === 'Waiting' || w.status === 'Offered')
      .sort((a, b) => Number(a.priority || 2) - Number(b.priority || 2));
  }, [allWaitlist]);

  const queueRank = useMemo(() => {
    if (!entry) return null;
    const idx = activeQueue.findIndex((w) => w.id === entry.id);
    return idx >= 0 ? idx + 1 : null;
  }, [activeQueue, entry]);

  const relatedAudits = useMemo(() => {
    if (appt) return appt.auditLogs || [];
    if (!entry) return [];
    const keys = [entry.code, entry.convertedBookingCode].filter(Boolean).map((s) => String(s).toUpperCase());
    return (audits || []).filter(
      (l) =>
        keys.includes(String(l.entityCode || '').toUpperCase()) ||
        keys.some((k) => String(l.detail || '').toUpperCase().includes(k))
    );
  }, [appt, entry, audits]);

  useVinaPageExport(
    entry || appt
      ? {
          title: entry ? `Hồ sơ Hàng chờ ${entry.code}` : `Xử lý Trễ hẹn / No-Show ${appt.code}`,
          onExportExcel: () =>
            exportTable(
              'xlsx',
              entry ? `Hồ sơ Hàng chờ ${entry.code}` : `Xử lý Trễ hẹn / No-Show ${appt.code}`,
              ['Hạng mục', 'Thông tin'],
              entry
                ? [
                    ['Mã Waitlist', entry.code],
                    ['Khách hàng / SĐT', `${entry.customerName} · ${entry.phone}`],
                    ['Biển số / VIN', `${entry.plate || '—'} · ${entry.vin || '—'}`],
                    ['Dịch vụ', entry.serviceType],
                    ['Ngày & Khung giờ mong muốn', `${fmtDate(entry.desiredDate)} (${entry.desiredTimeRange})`],
                    ['Mức ưu tiên', `Mức ${entry.priority}`],
                    ['Trạng thái', entry.status],
                    ['Mã lịch hẹn chuyển đổi', entry.convertedBookingCode || 'Chưa chuyển đổi'],
                    ['Ghi chú', entry.note || '—']
                  ]
                : [
                    ['Mã lịch hẹn', appt.code],
                    ['Khách hàng / SĐT', `${appt.customerName} · ${appt.phone}`],
                    ['Biển số', appt.plate || '—'],
                    ['Dịch vụ', appt.serviceType],
                    ['Giờ hẹn ban đầu', fmtDT(appt.preferredAt)],
                    ['Trạng thái', appt.statusText || appt.status],
                    ['Lý do hủy/No-Show', appt.cancelReason || '—']
                  ],
              `waitlist-${entry?.code || appt?.code || decodedId}`
            ),
          onExportPdf: () =>
            exportTable(
              'pdf',
              entry ? `Hồ sơ Hàng chờ ${entry.code}` : `Xử lý Trễ hẹn / No-Show ${appt.code}`,
              ['Hạng mục', 'Thông tin'],
              entry
                ? [
                    ['Mã Waitlist', entry.code],
                    ['Khách hàng / SĐT', `${entry.customerName} · ${entry.phone}`],
                    ['Biển số / VIN', `${entry.plate || '—'} · ${entry.vin || '—'}`],
                    ['Dịch vụ', entry.serviceType],
                    ['Ngày & Khung giờ mong muốn', `${fmtDate(entry.desiredDate)} (${entry.desiredTimeRange})`],
                    ['Mức ưu tiên', `Mức ${entry.priority}`],
                    ['Trạng thái', entry.status],
                    ['Mã lịch hẹn chuyển đổi', entry.convertedBookingCode || 'Chưa chuyển đổi'],
                    ['Ghi chú', entry.note || '—']
                  ]
                : [
                    ['Mã lịch hẹn', appt.code],
                    ['Khách hàng / SĐT', `${appt.customerName} · ${appt.phone}`],
                    ['Biển số', appt.plate || '—'],
                    ['Dịch vụ', appt.serviceType],
                    ['Giờ hẹn ban đầu', fmtDT(appt.preferredAt)],
                    ['Trạng thái', appt.statusText || appt.status],
                    ['Lý do hủy/No-Show', appt.cancelReason || '—']
                  ],
              `waitlist-${entry?.code || appt?.code || decodedId}`
            )
        }
      : null,
    [entry, appt, decodedId]
  );

  const handlePromote = async (e) => {
    e.preventDefault();
    if (!entry) return;
    setSaving(true);
    try {
      const res = await api(`/api/v1/waitlist/${entry.id}/promote`, {
        method: 'POST',
        body: promoteForm
      });
      onToast?.(true, `Đã chuyển đổi thành công Waitlist ${entry.code} → Lịch hẹn ${res.bookingCode}`);
      await loadData();
      onSaved?.();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast?.(false, err.message);
    } finally {
      setSaving(false);
    }
  };

  const handleCancelWaitlist = async () => {
    if (!entry) return;
    setSaving(true);
    try {
      await api(`/api/v1/waitlist/${entry.id}`, { method: 'DELETE' });
      onToast?.(true, `Đã hủy hồ sơ hàng chờ ${entry.code}`);
      await loadData();
      onSaved?.();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast?.(false, err.message);
    } finally {
      setSaving(false);
    }
  };

  const handleMarkNoShow = async () => {
    if (!appt) return;
    setSaving(true);
    try {
      await api(
        `/api/appointments/${encodeURIComponent(appt.code)}/cancel?noShow=true&reason=${encodeURIComponent('Khách trễ hẹn / Không đến (No-Show)')}`,
        { method: 'POST', body: {} }
      );
      onToast?.(true, `Đã chuyển ${appt.code} sang No-Show & giải phóng slot khoang.`);
      await loadData();
      onSaved?.();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast?.(false, err.message);
    } finally {
      setSaving(false);
    }
  };

  const handleReopenAppt = async () => {
    if (!appt) return;
    setSaving(true);
    try {
      await api(`/api/appointments/${encodeURIComponent(appt.code)}/reopen`, {
        method: 'POST',
        body: { reason: reopenReason || 'Khách quay lại đặt lịch mới' }
      });
      onToast?.(true, `Đã mở lại lịch hẹn ${appt.code}`);
      await loadData();
      onSaved?.();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast?.(false, err.message);
    } finally {
      setSaving(false);
    }
  };

  const handleRescheduleAppt = async (e) => {
    e.preventDefault();
    if (!appt) return;
    setSaving(true);
    try {
      await api(`/api/appointments/${encodeURIComponent(appt.code)}/reschedule`, {
        method: 'POST',
        body: reschedForm
      });
      onToast?.(true, `Đã dời lịch ${appt.code} sang ${fmtDT(reschedForm.newPreferredAt)}`);
      await loadData();
      onSaved?.();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast?.(false, err.message);
    } finally {
      setSaving(false);
    }
  };

  if (loading && !entry && !appt) {
    return (
      <div className="mb-fp-page" data-no-row-detail="true">
        <div className="card"><div className="muted">Đang tải hồ sơ Hàng chờ / No-Show {decodedId}...</div></div>
      </div>
    );
  }

  if (!entry && !appt) {
    return (
      <div className="mb-fp-page" data-no-row-detail="true">
        <div className="card">
          <h3 style={{ marginTop: 0 }}>Không tìm thấy Hồ sơ Hàng chờ {decodedId}</h3>
          <p className="muted">Mã Waitlist hoặc mã lịch trễ hẹn không tồn tại.</p>
          <button type="button" className="btn sm ghost" onClick={() => navigate('/waitlist')}>
            ← Quay lại Hàng chờ &amp; No-Show
          </button>
        </div>
      </div>
    );
  }

  /* ==================== WAITLIST ENTRY DETAIL ==================== */
  if (entry) {
    const prio = PRIORITY_META[entry.priority] || PRIORITY_META[2];
    const activeStepIdx = WL_STEPS.findIndex((s) => s.key === entry.status);
    const desiredDay = String(entry.desiredDate || new Date().toISOString()).slice(0, 10);

    return (
      <div className="mb-fp-page" data-no-row-detail="true">
        <div className="card">
          <div className="mb-fp-head-top">
            <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
              <button type="button" className="btn sm ghost" onClick={() => navigate('/waitlist')}>
                ← Hàng chờ &amp; No-Show
              </button>
              <span className="badge primary mono">{entry.code}</span>
              <span className={`badge ${prio.cls}`}>{prio.label}</span>
              <StatusBadge status={entry.status} />
              <span className="badge secondary">{entry.dealerCode}</span>
            </div>
            <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap' }}>
              {entry.convertedBookingCode && (
                <button
                  type="button"
                  className="btn sm info"
                  onClick={() =>
                    onOpenDetail
                      ? onOpenDetail(entry.convertedBookingCode)
                      : navigate(`/appointments/${encodeURIComponent(entry.convertedBookingCode)}`)
                  }
                >
                  Mở Lịch hẹn {entry.convertedBookingCode} →
                </button>
              )}
              {(entry.status === 'Waiting' || entry.status === 'Offered') && (
                <>
                  <button type="button" className="btn sm success" onClick={() => setTab('convert')}>
                    Xếp slot chuyển đổi ngay
                  </button>
                  <button type="button" className="btn sm danger" disabled={saving} onClick={handleCancelWaitlist}>
                    Hủy khỏi hàng chờ
                  </button>
                </>
              )}
            </div>
          </div>

          <h2 style={{ margin: '10px 0 4px', fontSize: 21 }}>
            {entry.customerName} — {entry.serviceType}
          </h2>
          <div className="muted" style={{ marginBottom: 12 }}>
            SĐT: <strong className="mono">{entry.phone}</strong> · Biển số: <strong className="mono">{entry.plate || '—'}</strong> · Mong muốn: <strong>{fmtDate(entry.desiredDate)} ({entry.desiredTimeRange})</strong>
          </div>

          <div className="stepper">
            {entry.status === 'Cancelled' ? (
              <StatusBadge status="Cancelled" />
            ) : (
              WL_STEPS.map((s, idx) => {
                const cls = idx < activeStepIdx ? 'done' : idx === activeStepIdx ? 'active' : '';
                return <span key={s.key} className={`step-chip ${cls}`}>{s.label}</span>;
              })
            )}
          </div>
        </div>

        <div className="mb-fp-kpis">
          <div className="mb-fp-kpi">
            <span className="muted">Thứ tự Hàng chờ Ưu tiên</span>
            <strong className="tnum" style={{ fontSize: 18 }}>
              {queueRank ? `#${queueRank} / ${activeQueue.length} khách` : 'Đã rời hàng chờ'}
            </strong>
            <span className="muted">{prio.label}</span>
          </div>
          <div className="mb-fp-kpi">
            <span className="muted">Ngày &amp; Khung giờ mong muốn</span>
            <strong className="tnum" style={{ fontSize: 18 }}>{fmtDate(entry.desiredDate)}</strong>
            <span className="muted">Khung: {entry.desiredTimeRange}</span>
          </div>
          <div className="mb-fp-kpi">
            <span className="muted">Dịch vụ yêu cầu</span>
            <strong style={{ fontSize: 18 }}>{entry.serviceCode || 'STD'}</strong>
            <span className="muted">{entry.serviceType}</span>
          </div>
          <div className="mb-fp-kpi">
            <span className="muted">Trạng thái Chuyển đổi</span>
            <strong className="mono" style={{ fontSize: 18 }}>{entry.convertedBookingCode || 'Chưa xếp slot'}</strong>
            <span className="muted">{entry.offeredAt ? `Mời slot lúc ${fmtDT(entry.offeredAt)}` : `Tạo lúc ${fmtDT(entry.createdAt)}`}</span>
          </div>
        </div>

        <div className="mb-fp-tabs">
          {[
            { k: 'overview', l: `1. Khách hàng & Hàng chờ Ưu tiên (${activeQueue.length})` },
            { k: 'convert', l: '2. Kiểm tra Slot trống & Chuyển đổi Lịch hẹn' },
            { k: 'history', l: `3. Lịch sử Trạng thái & Audit (${relatedAudits.length})` }
          ].map((t) => (
            <button key={t.k} type="button" className={`mb-fp-tab ${tab === t.k ? 'active' : ''}`} onClick={() => setTab(t.k)}>
              {t.l}
            </button>
          ))}
        </div>

        {tab === 'overview' && (
          <div className="mb-fp-grid-2">
            <div className="card">
              <h3 className="card-title" style={{ marginBottom: 12 }}>Hồ sơ Khách hàng &amp; Yêu cầu Waitlist</h3>
              <div className="mb-kv-grid">
                <div><div className="muted">Khách hàng</div><strong>{entry.customerName}</strong></div>
                <div><div className="muted">Số điện thoại</div><strong className="mono">{entry.phone}</strong></div>
                <div><div className="muted">Biển số xe</div><strong className="mono">{entry.plate || '—'}</strong></div>
                <div><div className="muted">Số khung (VIN)</div><strong className="mono">{entry.vin || customerKyc?.vin || '—'}</strong></div>
                <div><div className="muted">Chi nhánh</div><strong>{entry.dealerCode}</strong></div>
                <div><div className="muted">Phân hạng CRM</div><span className="badge info">{customerKyc?.tier || 'Standard'}</span></div>
                <div><div className="muted">Thời điểm đăng ký chờ</div><strong className="tnum">{fmtDT(entry.createdAt)}</strong></div>
                <div><div className="muted">Thời điểm mời slot</div><strong className="tnum">{fmtDT(entry.offeredAt)}</strong></div>
                <div style={{ gridColumn: '1 / -1' }}>
                  <div className="muted">Ghi chú yêu cầu</div>
                  <div style={{ marginTop: 4, padding: 10, borderRadius: 8, background: '#f8fafc', border: '1px solid var(--border)' }}>
                    {entry.note || 'Không có ghi chú bổ sung.'}
                  </div>
                </div>
              </div>
            </div>

            <div className="card">
              <h3 className="card-title" style={{ marginBottom: 12 }}>Hàng chờ Ưu tiên Đang mở ({activeQueue.length})</h3>
              <div className="table-wrap" data-no-row-detail="true">
                <table>
                  <thead><tr><th>#</th><th>Mã WL</th><th>Khách hàng</th><th>Ngày / Khung</th><th>Ưu tiên</th><th>Trạng thái</th></tr></thead>
                  <tbody>
                    {activeQueue.length === 0 && (
                      <tr><td colSpan={6} className="muted">Không còn khách nào trong hàng chờ.</td></tr>
                    )}
                    {activeQueue.map((w, idx) => (
                      <tr
                        key={w.id}
                        data-no-row-detail="true"
                        onClick={() => navigate(`/waitlist/${encodeURIComponent(w.code || w.id)}`, { state: { waitlistItem: w } })}
                        style={{ cursor: 'pointer', background: w.id === entry.id ? '#eff6ff' : undefined }}
                      >
                        <td className="tnum"><strong>#{idx + 1}</strong></td>
                        <td className="mono"><strong>{w.code}</strong></td>
                        <td><strong>{w.customerName}</strong><div className="muted mono">{w.phone}</div></td>
                        <td className="tnum">{fmtDate(w.desiredDate)}<div className="muted">{w.desiredTimeRange}</div></td>
                        <td><span className={`badge ${w.priority === 1 ? 'danger' : 'info'}`}>Mức {w.priority}</span></td>
                        <td><StatusBadge status={w.status} /></td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>
          </div>
        )}

        {tab === 'convert' && (
          <div className="mb-fp-grid-2">
            <div className="card">
              <h3 className="card-title" style={{ marginBottom: 12 }}>
                Khung giờ trống tại {entry.dealerCode} ngày {fmtDate(entry.desiredDate)}
              </h3>
              <p className="muted" style={{ marginTop: 0 }}>
                Nhấn vào khung giờ còn chỗ bên dưới để tự động điền vào biểu mẫu chuyển đổi lịch hẹn.
              </p>
              <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(105px, 1fr))', gap: 8 }}>
                {(slots?.hours || []).map((h) => {
                  const full = Number(h.available || 0) <= 0;
                  return (
                    <button
                      key={h.hour}
                      type="button"
                      disabled={full || entry.status === 'Converted' || entry.status === 'Cancelled'}
                      onClick={() => setPromoteForm((prev) => ({ ...prev, preferredAt: `${desiredDay}T${h.hour}` }))}
                      style={{
                        padding: '9px 10px', borderRadius: 9, textAlign: 'left', cursor: full ? 'not-allowed' : 'pointer',
                        border: promoteForm.preferredAt.endsWith(h.hour) ? '2px solid var(--brand)' : '1px solid var(--border)',
                        background: full ? '#fef2f2' : 'var(--brand-soft)'
                      }}
                    >
                      <div className="mono" style={{ fontWeight: 700, fontSize: 13 }}>{h.hour}</div>
                      <div className="tnum" style={{ fontSize: 12, fontWeight: 700, color: full ? 'var(--err)' : 'var(--brand)' }}>
                        Còn {h.available}/{h.capacity} slot
                      </div>
                    </button>
                  );
                })}
                {(slots?.hours || []).length === 0 && (
                  <div className="muted">Chưa tải được ma trận khung giờ trống.</div>
                )}
              </div>
            </div>

            <div className="card">
              <h3 className="card-title" style={{ marginBottom: 12 }}>Chuyển đổi Waitlist → Lịch hẹn Chính thức</h3>
              {entry.status === 'Converted' ? (
                <div className="flash ok">
                  <span>✓ Đã chuyển đổi thành Lịch hẹn <strong className="mono">{entry.convertedBookingCode}</strong>.</span>
                  <button
                    type="button"
                    className="btn xs info"
                    onClick={() =>
                      onOpenDetail
                        ? onOpenDetail(entry.convertedBookingCode)
                        : navigate(`/appointments/${encodeURIComponent(entry.convertedBookingCode)}`)
                    }
                  >
                    Mở Lịch hẹn →
                  </button>
                </div>
              ) : entry.status === 'Cancelled' ? (
                <div className="muted">Hồ sơ hàng chờ này đã bị hủy.</div>
              ) : (
                <form onSubmit={handlePromote}>
                  <div className="form-grid">
                    <div>
                      <label>Thời gian hẹn chính thức *</label>
                      <input
                        type="datetime-local"
                        required
                        value={promoteForm.preferredAt}
                        onChange={(e) => setPromoteForm({ ...promoteForm, preferredAt: e.target.value })}
                      />
                    </div>
                    <div>
                      <label>Khoang dịch vụ *</label>
                      <select required value={promoteForm.bayCode} onChange={(e) => setPromoteForm({ ...promoteForm, bayCode: e.target.value })}>
                        <option value="">-- Chọn khoang --</option>
                        {bays.filter((b) => b.active && b.maintenanceStatus === 'Ready').map((b) => (
                          <option key={b.code} value={b.code}>{b.code} — {b.name} ({b.bayType})</option>
                        ))}
                      </select>
                    </div>
                    <div>
                      <label>Kỹ thuật viên *</label>
                      <select required value={promoteForm.engineer} onChange={(e) => setPromoteForm({ ...promoteForm, engineer: e.target.value })}>
                        <option value="">-- Chọn KTV --</option>
                        {engineers.filter((x) => x.active).map((x) => (
                          <option key={x.code} value={x.name}>{x.code} — {x.name} ({x.skillLevel})</option>
                        ))}
                      </select>
                    </div>
                    <div>
                      <label>Cố vấn Dịch vụ (CVDV)</label>
                      <select value={promoteForm.advisorName} onChange={(e) => setPromoteForm({ ...promoteForm, advisorName: e.target.value })}>
                        <option value="">-- Tự động phân bổ --</option>
                        {advisors.map((a) => (
                          <option key={a.code} value={a.fullName}>{a.fullName} ({a.dealerCode})</option>
                        ))}
                      </select>
                    </div>
                  </div>
                  <div style={{ marginTop: 14, display: 'flex', gap: 8, flexWrap: 'wrap' }}>
                    <button type="submit" className="btn sm success" disabled={saving}>
                      {saving ? 'Đang xếp lịch...' : '✓ Xác nhận Chuyển đổi thành Lịch hẹn'}
                    </button>
                    <button type="button" className="btn sm danger" disabled={saving} onClick={handleCancelWaitlist}>
                      Hủy khỏi hàng chờ
                    </button>
                  </div>
                </form>
              )}
            </div>
          </div>
        )}

        {tab === 'history' && (
          <div className="card">
            <h3 className="card-title" style={{ marginBottom: 12 }}>Lịch sử Trạng thái &amp; Audit ({relatedAudits.length})</h3>
            <div className="table-wrap" data-no-row-detail="true">
              <table>
                <thead><tr><th>Thời điểm</th><th>Mã thực thể</th><th>Hành động</th><th>Chuyển trạng thái</th><th>Người thực hiện</th><th>Chi tiết</th></tr></thead>
                <tbody>
                  {relatedAudits.length === 0 && (
                    <tr><td colSpan={6} className="muted">Hồ sơ hàng chờ {entry.code} được tạo lúc {fmtDT(entry.createdAt)}. Chưa có log chuyển đổi phát sinh thêm.</td></tr>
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
        )}
      </div>
    );
  }

  /* ==================== LATE / NO-SHOW APPOINTMENT RECOVERY ==================== */
  return (
    <div className="mb-fp-page" data-no-row-detail="true">
      <div className="card">
        <div className="mb-fp-head-top">
          <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
            <button type="button" className="btn sm ghost" onClick={() => navigate('/waitlist')}>
              ← Hàng chờ &amp; No-Show
            </button>
            <span className="badge primary mono">{appt.code}</span>
            <StatusBadge status={appt.status} />
            <span className="badge secondary">{appt.dealerCode}</span>
          </div>
          <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap' }}>
            <button
              type="button"
              className="btn sm ghost"
              onClick={() => (onOpenDetail ? onOpenDetail(appt.code) : navigate(`/appointments/${encodeURIComponent(appt.code)}`))}
            >
              Mở Hồ sơ Lịch hẹn đầy đủ →
            </button>
            {(appt.status === 'Requested' || appt.status === 'Confirmed') && (
              <button type="button" className="btn sm danger" disabled={saving} onClick={handleMarkNoShow}>
                Đánh dấu No-Show &amp; Nhả Slot
              </button>
            )}
            {(appt.status === 'NoShow' || appt.status === 'Cancelled') && (
              <button type="button" className="btn sm info" disabled={saving} onClick={handleReopenAppt}>
                Mở lại lịch hẹn
              </button>
            )}
          </div>
        </div>

        <h2 style={{ margin: '10px 0 4px', fontSize: 21 }}>
          Xử lý Trễ hẹn / No-Show — {appt.customerName} ({appt.plate || appt.code})
        </h2>
        <div className="muted">
          SĐT: <strong className="mono">{appt.phone}</strong> · Dịch vụ: <strong>{appt.serviceType}</strong> · Giờ hẹn ban đầu: <strong>{fmtDT(appt.preferredAt)}</strong> · Khoang: <strong>{appt.bayCode || 'Chưa gán'}</strong>
        </div>
      </div>

      <div className="mb-fp-grid-2">
        <div className="card">
          <h3 className="card-title" style={{ marginBottom: 12 }}>
            {appt.status === 'NoShow' || appt.status === 'Cancelled'
              ? 'Mở lại lịch hẹn khi khách liên hệ quay lại'
              : 'Dời lịch hẹn sang khung giờ mới'}
          </h3>
          {appt.status === 'NoShow' || appt.status === 'Cancelled' ? (
            <div style={{ display: 'flex', flexDirection: 'column', gap: 10 }}>
              <div>
                <label>Lý do mở lại lịch hẹn *</label>
                <input value={reopenReason} onChange={(e) => setReopenReason(e.target.value)} />
              </div>
              <div>
                <button type="button" className="btn sm info" disabled={saving} onClick={handleReopenAppt}>
                  {saving ? 'Đang xử lý...' : '✓ Xác nhận Mở lại Lịch hẹn'}
                </button>
              </div>
            </div>
          ) : (
            <form onSubmit={handleRescheduleAppt}>
              <div className="form-grid">
                <div>
                  <label>Thời gian hẹn mới *</label>
                  <input
                    type="datetime-local"
                    required
                    value={reschedForm.newPreferredAt}
                    onChange={(e) => setReschedForm({ ...reschedForm, newPreferredAt: e.target.value })}
                  />
                </div>
                <div>
                  <label>Khoang dự kiến</label>
                  <select value={reschedForm.bayCode} onChange={(e) => setReschedForm({ ...reschedForm, bayCode: e.target.value })}>
                    <option value="">-- Giữ nguyên --</option>
                    {bays.filter((b) => b.active && b.maintenanceStatus === 'Ready').map((b) => (
                      <option key={b.code} value={b.code}>{b.code} — {b.name}</option>
                    ))}
                  </select>
                </div>
                <div>
                  <label>Kỹ thuật viên</label>
                  <select value={reschedForm.engineer} onChange={(e) => setReschedForm({ ...reschedForm, engineer: e.target.value })}>
                    <option value="">-- Giữ nguyên --</option>
                    {engineers.filter((x) => x.active).map((x) => (
                      <option key={x.code} value={x.name}>{x.code} — {x.name}</option>
                    ))}
                  </select>
                </div>
                <div>
                  <label>Lý do dời lịch</label>
                  <input value={reschedForm.reason} onChange={(e) => setReschedForm({ ...reschedForm, reason: e.target.value })} />
                </div>
              </div>
              <div style={{ marginTop: 12, display: 'flex', gap: 8 }}>
                <button type="submit" className="btn sm" disabled={saving}>Xác nhận Dời lịch</button>
                <button type="button" className="btn sm danger" disabled={saving} onClick={handleMarkNoShow}>Chuyển No-Show</button>
              </div>
            </form>
          )}
        </div>

        <div className="card">
          <h3 className="card-title" style={{ marginBottom: 12 }}>Khách Hàng chờ sẵn sàng Lấp chỗ ({activeQueue.length})</h3>
          <div className="table-wrap" data-no-row-detail="true">
            <table>
              <thead><tr><th>Mã WL</th><th>Khách hàng</th><th>Dịch vụ</th><th>Ưu tiên</th><th>Thao tác</th></tr></thead>
              <tbody>
                {activeQueue.length === 0 && (
                  <tr><td colSpan={5} className="muted">Hiện không có khách đang chờ lấp slot.</td></tr>
                )}
                {activeQueue.map((w) => (
                  <tr
                    key={w.id}
                    data-no-row-detail="true"
                    onClick={() => navigate(`/waitlist/${encodeURIComponent(w.code || w.id)}`, { state: { waitlistItem: w } })}
                    style={{ cursor: 'pointer' }}
                  >
                    <td className="mono"><strong>{w.code}</strong></td>
                    <td><strong>{w.customerName}</strong><div className="muted mono">{w.phone}</div></td>
                    <td>{w.serviceType}</td>
                    <td><span className={`badge ${w.priority === 1 ? 'danger' : 'info'}`}>Mức {w.priority}</span></td>
                    <td onClick={(e) => e.stopPropagation()}>
                      <button
                        type="button"
                        className="btn xs success"
                        onClick={() => navigate(`/waitlist/${encodeURIComponent(w.code || w.id)}`, { state: { waitlistItem: w } })}
                      >
                        Lấp chỗ →
                      </button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      </div>

      <div className="card">
        <h3 className="card-title" style={{ marginBottom: 12 }}>Lịch sử Trạng thái &amp; Audit ({relatedAudits.length})</h3>
        <div className="table-wrap" data-no-row-detail="true">
          <table>
            <thead><tr><th>Thời điểm</th><th>Hành động</th><th>Chuyển trạng thái</th><th>Người thực hiện</th><th>Chi tiết</th></tr></thead>
            <tbody>
              {relatedAudits.length === 0 && (
                <tr><td colSpan={5} className="muted">Chưa có nhật ký kiểm toán.</td></tr>
              )}
              {relatedAudits.map((l) => (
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
  );
}
