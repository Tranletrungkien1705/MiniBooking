import React, { useCallback, useEffect, useMemo, useState } from 'react';
import { useLocation, useNavigate, useParams } from 'react-router-dom';
import { api, exportTable, fmtDate, fmtDT } from '../api';
import { StatusBadge } from '../components/UiKit';
import { useVinaPageExport } from '../vinacore-ui';

const RECALL_STATUS_META = {
  PendingContact: { label: 'Chờ liên hệ đặt hẹn', cls: 'warning' },
  Booked: { label: 'Đã tạo lịch Xưởng', cls: 'info' },
  Completed: { label: 'Đã khắc phục xong', cls: 'success' }
};

const RECALL_STEPS = [
  { key: 'PendingContact', label: '1. Xác định VIN & Chờ liên hệ' },
  { key: 'Booked', label: '2. Đã đặt Khoang & Chuẩn bị Kit' },
  { key: 'Completed', label: '3. Đã khắc phục & Đóng Recall' }
];

export default function RecallDetailPage({ onOpenDetail, onToast, refreshKey, onSaved }) {
  const { id } = useParams();
  const navigate = useNavigate();
  const location = useLocation();
  const decodedId = useMemo(() => decodeURIComponent(id || ''), [id]);

  const [tab, setTab] = useState('overview');
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);

  const [campaigns, setCampaigns] = useState([]);
  const [allItems, setAllItems] = useState([]);
  const [item, setItem] = useState(location.state?.recallItem || null);
  const [campaign, setCampaign] = useState(location.state?.campaign || null);
  const [linkedAppt, setLinkedAppt] = useState(null);
  const [vehicleInfo, setVehicleInfo] = useState(null);

  const [bays, setBays] = useState([]);
  const [engineers, setEngineers] = useState([]);
  const [dealers, setDealers] = useState([]);
  const [services, setServices] = useState([]);

  const [bookForm, setBookForm] = useState(() => ({
    preferredAt: new Date(Date.now() + 86400000).toISOString().slice(0, 10) + 'T09:00',
    dealerCode: 'VN001',
    bayCode: '',
    engineer: '',
    note: ''
  }));

  const [partsCheck, setPartsCheck] = useState({
    kitAllocated: true,
    serialVerified: true,
    tsbReviewed: true,
    warrantyClaimReady: true
  });

  const loadData = useCallback(async () => {
    setLoading(true);
    try {
      const [cRes, iRes, bRes, eRes, dRes, sRes] = await Promise.all([
        api('/api/v1/recall-campaigns').catch(() => ({ items: [] })),
        api('/api/v1/recall-campaigns/items?page=1&pageSize=50').catch(() => ({ items: [] })),
        api('/api/bays?pageSize=50').catch(() => ({ items: [] })),
        api('/api/engineers?pageSize=50').catch(() => ({ items: [] })),
        api('/api/v1/masters/dealers?pageSize=50').catch(() => ({ items: [] })),
        api('/api/v1/masters/service-catalogs?pageSize=50').catch(() => ({ items: [] }))
      ]);

      const campList = cRes.items || [];
      const itemList = iRes.items || [];
      const bayList = bRes.items || [];
      const engList = eRes.items || [];

      setCampaigns(campList);
      setAllItems(itemList);
      setBays(bayList);
      setEngineers(engList);
      setDealers(dRes.items || []);
      setServices(sRes.items || []);

      let matchedItem = itemList.find(
        (x) =>
          String(x.id) === decodedId ||
          String(x.vin || '').toLowerCase() === decodedId.toLowerCase()
      );
      let matchedCamp = null;

      if (matchedItem) {
        matchedCamp = campList.find((c) => c.campaignCode === matchedItem.campaignCode) || null;
      } else {
        matchedCamp = campList.find((c) => String(c.campaignCode || '').toLowerCase() === decodedId.toLowerCase()) || null;
        if (matchedCamp) {
          matchedItem = itemList.find((x) => x.campaignCode === matchedCamp.campaignCode) || null;
        }
      }

      setItem(matchedItem || null);
      setCampaign(matchedCamp || null);

      const readyBay = bayList.find((b) => b.active && b.maintenanceStatus === 'Ready');
      const activeEng = engList.find((e) => e.active);

      if (matchedItem) {
        setBookForm((prev) => ({
          ...prev,
          dealerCode: matchedItem.dealerCode || prev.dealerCode || 'VN001',
          bayCode: prev.bayCode || readyBay?.code || 'KHOANG-02',
          engineer: prev.engineer || activeEng?.name || ''
        }));

        const [apptRes, custRes] = await Promise.all([
          matchedItem.appointmentCode
            ? api(`/api/appointments/${encodeURIComponent(matchedItem.appointmentCode)}`).catch(() => null)
            : Promise.resolve(null),
          api(`/api/v1/masters/customers?q=${encodeURIComponent(matchedItem.vin || matchedItem.phone || '')}&page=1&pageSize=15`).catch(() => ({ items: [] }))
        ]);

        setLinkedAppt(apptRes);
        if (apptRes) {
          setBookForm((prev) => ({
            ...prev,
            dealerCode: apptRes.dealerCode || prev.dealerCode,
            bayCode: apptRes.bayCode || prev.bayCode,
            engineer: apptRes.engineer || prev.engineer
          }));
        }
        const custItems = custRes.items || [];
        const matchedVeh = custItems.find((v) => v.vin === matchedItem.vin || v.phone === matchedItem.phone) || custItems[0] || null;
        setVehicleInfo(matchedVeh);
      } else {
        setLinkedAppt(null);
        setVehicleInfo(null);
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

  const campaignItems = useMemo(() => {
    const code = campaign?.campaignCode || item?.campaignCode;
    if (!code) return [];
    return allItems.filter((x) => x.campaignCode === code);
  }, [allItems, campaign, item]);

  const recallCatalog = useMemo(() => {
    return services.find((s) => s.serviceCode === 'RECALL-SVC' || (s.partsKitCode && s.partsKitCode === campaign?.partsKitCode)) || null;
  }, [services, campaign]);

  const completionPct = useMemo(() => {
    if (!campaign || !campaign.affectedCount) return 0;
    return Math.min(100, Math.round((Number(campaign.completedCount || 0) * 100) / Math.max(1, Number(campaign.affectedCount))));
  }, [campaign]);

  const partsReadyCount = useMemo(
    () => Object.values(partsCheck).filter(Boolean).length,
    [partsCheck]
  );

  useVinaPageExport(
    item || campaign
      ? {
          title: `Hồ sơ Triệu hồi ${item ? item.vin : campaign?.campaignCode}`,
          onExportExcel: () =>
            exportTable(
              'xlsx',
              `Hồ sơ Triệu hồi ${campaign?.campaignCode || item?.campaignCode || decodedId}`,
              ['Hạng mục', 'Thông tin'],
              [
                ['Mã chiến dịch', campaign?.campaignCode || item?.campaignCode || '—'],
                ['Tiêu đề chiến dịch', campaign?.title || '—'],
                ['Mức độ / Dòng xe', `${campaign?.severity || '—'} · ${campaign?.modelScope || '—'}`],
                ['Bộ phụ tùng Kit', campaign?.partsKitCode || 'N/A'],
                ['Số khung VIN', item?.vin || '—'],
                ['Biển số', item?.plate || '—'],
                ['Khách hàng / SĐT', item ? `${item.customerName} · ${item.phone}` : '—'],
                ['Lịch hẹn Xưởng / RO', `${item?.appointmentCode || 'Chưa đặt'} / ${linkedAppt?.roNo || '—'}`],
                ['Khoang / KTV', `${linkedAppt?.bayCode || 'Chưa gán'} / ${linkedAppt?.engineer || 'Chưa gán'}`],
                ['Trạng thái Recall', item?.status || campaign?.status || '—']
              ],
              `trieu-hoi-${item?.vin || campaign?.campaignCode || decodedId}`
            ),
          onExportPdf: () =>
            exportTable(
              'pdf',
              `Hồ sơ Triệu hồi ${campaign?.campaignCode || item?.campaignCode || decodedId}`,
              ['Hạng mục', 'Thông tin'],
              [
                ['Mã chiến dịch', campaign?.campaignCode || item?.campaignCode || '—'],
                ['Tiêu đề chiến dịch', campaign?.title || '—'],
                ['Mức độ / Dòng xe', `${campaign?.severity || '—'} · ${campaign?.modelScope || '—'}`],
                ['Bộ phụ tùng Kit', campaign?.partsKitCode || 'N/A'],
                ['Số khung VIN', item?.vin || '—'],
                ['Biển số', item?.plate || '—'],
                ['Khách hàng / SĐT', item ? `${item.customerName} · ${item.phone}` : '—'],
                ['Lịch hẹn Xưởng / RO', `${item?.appointmentCode || 'Chưa đặt'} / ${linkedAppt?.roNo || '—'}`],
                ['Khoang / KTV', `${linkedAppt?.bayCode || 'Chưa gán'} / ${linkedAppt?.engineer || 'Chưa gán'}`],
                ['Trạng thái Recall', item?.status || campaign?.status || '—']
              ],
              `trieu-hoi-${item?.vin || campaign?.campaignCode || decodedId}`
            )
        }
      : null,
    [item, campaign, linkedAppt, decodedId]
  );

  const handleBookRecall = async (e) => {
    e.preventDefault();
    if (!item) return;
    setSaving(true);
    try {
      const res = await api(`/api/v1/recall-campaigns/items/${item.id}/book`, {
        method: 'POST',
        body: bookForm
      });
      onToast?.(true, `Đã tạo lịch hẹn xưởng ${res.appointmentCode} cho VIN ${item.vin}`);
      await loadData();
      onSaved?.();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast?.(false, err.message);
    } finally {
      setSaving(false);
    }
  };

  const handleReassignBay = async (e) => {
    e.preventDefault();
    if (!linkedAppt) return;
    if (!bookForm.bayCode || !bookForm.engineer) {
      onToast?.(false, 'Vui lòng chọn cả Khoang dịch vụ và Kỹ thuật viên.');
      return;
    }
    setSaving(true);
    try {
      await api(`/api/appointments/${encodeURIComponent(linkedAppt.code)}/assign`, {
        method: 'POST',
        body: { bayCode: bookForm.bayCode, engineer: bookForm.engineer }
      });
      onToast?.(true, `Đã cập nhật Khoang ${bookForm.bayCode} & KTV ${bookForm.engineer} cho lệnh ${linkedAppt.code}`);
      await loadData();
      onSaved?.();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast?.(false, err.message);
    } finally {
      setSaving(false);
    }
  };

  const handleCompleteRecall = async () => {
    if (!item) return;
    setSaving(true);
    try {
      await api(`/api/v1/recall-campaigns/items/${item.id}/complete`, {
        method: 'POST',
        body: {}
      });
      onToast?.(true, `Đã đánh dấu hoàn tất chiến dịch triệu hồi cho VIN ${item.vin}`);
      await loadData();
      onSaved?.();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast?.(false, err.message);
    } finally {
      setSaving(false);
    }
  };

  if (loading && !item && !campaign) {
    return (
      <div className="mb-fp-page" data-no-row-detail="true">
        <div className="card"><div className="muted">Đang tải hồ sơ Triệu hồi {decodedId}...</div></div>
      </div>
    );
  }

  if (!item && !campaign) {
    return (
      <div className="mb-fp-page" data-no-row-detail="true">
        <div className="card">
          <h3 style={{ marginTop: 0 }}>Không tìm thấy Hồ sơ Triệu hồi {decodedId}</h3>
          <p className="muted">Mã VIN hoặc mã chiến dịch triệu hồi không tồn tại trong hệ thống.</p>
          <button type="button" className="btn sm ghost" onClick={() => navigate('/recall-booking')}>
            ← Quay lại Danh sách Triệu hồi
          </button>
        </div>
      </div>
    );
  }

  const stMeta = RECALL_STATUS_META[item?.status] || { label: item?.status || campaign?.status || 'Open', cls: 'info' };
  const activeStepIdx = RECALL_STEPS.findIndex((s) => s.key === item?.status);

  return (
    <div className="mb-fp-page" data-no-row-detail="true">
      <div className="card">
        <div className="mb-fp-head-top">
          <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
            <button type="button" className="btn sm ghost" onClick={() => navigate('/recall-booking')}>
              ← Kiểm tra Triệu hồi
            </button>
            <span className="badge primary mono">{campaign?.campaignCode || item?.campaignCode}</span>
            <span className={`badge ${campaign?.severity === 'Safety' ? 'danger' : 'info'}`}>
              {campaign?.severity || 'Recall'}
            </span>
            <span className={`badge ${stMeta.cls}`}>{stMeta.label}</span>
            {item?.appointmentCode && (
              <span className="badge info mono">Lịch hẹn: {item.appointmentCode}</span>
            )}
          </div>
          <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap' }}>
            {item?.appointmentCode && (
              <button
                type="button"
                className="btn sm ghost"
                onClick={() => (onOpenDetail ? onOpenDetail(item.appointmentCode) : navigate(`/appointments/${encodeURIComponent(item.appointmentCode)}`))}
              >
                Mở Hồ sơ Lịch hẹn {item.appointmentCode} →
              </button>
            )}
            {item && item.status === 'PendingContact' && (
              <button type="button" className="btn sm" onClick={() => setTab('workshop')}>
                Đặt lịch Khoang Xưởng
              </button>
            )}
            {item && item.status !== 'Completed' && (
              <button type="button" className="btn sm success" disabled={saving} onClick={handleCompleteRecall}>
                ✓ Xác nhận Đã khắc phục
              </button>
            )}
          </div>
        </div>

        <h2 style={{ margin: '10px 0 4px', fontSize: 21 }}>
          {item ? `${item.customerName} — VIN ${item.vin}` : `${campaign.campaignCode}: ${campaign.title}`}
        </h2>
        <div className="muted" style={{ marginBottom: 12 }}>
          Chiến dịch: <strong>{campaign?.title || item?.campaignCode}</strong> · Dòng xe: <strong>{campaign?.modelScope || '—'}</strong> · Kit phụ tùng: <strong className="mono">{campaign?.partsKitCode || 'N/A'}</strong> · Định mức: <strong>{campaign?.estimatedMinutes || 60} phút</strong>
        </div>

        {item && (
          <div className="stepper">
            {RECALL_STEPS.map((s, idx) => {
              const cls = idx < activeStepIdx ? 'done' : idx === activeStepIdx ? 'active' : '';
              return <span key={s.key} className={`step-chip ${cls}`}>{s.label}</span>;
            })}
          </div>
        )}
      </div>

      <div className="mb-fp-kpis">
        <div className="mb-fp-kpi">
          <span className="muted">Mức độ &amp; Hạn hoàn thành</span>
          <strong style={{ fontSize: 18, color: campaign?.severity === 'Safety' ? 'var(--err)' : 'var(--info)' }}>
            {campaign?.severity === 'Safety' ? 'An toàn Khẩn cấp' : (campaign?.severity || 'ServiceAction')}
          </strong>
          <span className="muted">Hạn chiến dịch: {fmtDate(campaign?.dueDate)}</span>
        </div>
        <div className="mb-fp-kpi">
          <span className="muted">Tiến độ toàn Chiến dịch</span>
          <strong className="tnum" style={{ fontSize: 18 }}>{campaign?.completedCount || 0} / {campaign?.affectedCount || 0} xe ({completionPct}%)</strong>
          <span className="muted">Đã đặt hẹn xưởng: {campaign?.bookedCount || 0} xe</span>
        </div>
        <div className="mb-fp-kpi">
          <span className="muted">Bộ phụ tùng (Parts Kit)</span>
          <strong className="mono" style={{ fontSize: 18 }}>{campaign?.partsKitCode || 'STANDARD-KIT'}</strong>
          <span className="muted">Sẵn sàng: {partsReadyCount}/4 kiểm tra · {linkedAppt?.partsPreCheckStatus || 'Ready'}</span>
        </div>
        <div className="mb-fp-kpi">
          <span className="muted">Khoang &amp; Lệnh sửa chữa (RO)</span>
          <strong className="mono" style={{ fontSize: 18 }}>{linkedAppt?.bayCode || (item?.appointmentCode ? 'Đã giữ lịch' : 'Chưa đặt')}</strong>
          <span className="muted">RO: {linkedAppt?.roNo || 'Chưa Check-in'} · KTV: {linkedAppt?.engineer || 'Chưa gán'}</span>
        </div>
      </div>

      <div className="mb-fp-tabs">
        {[
          { k: 'overview', l: '1. Thông số Chiến dịch, VIN & Khách hàng' },
          { k: 'workshop', l: '2. Phân bổ Khoang Xưởng & Sẵn sàng Phụ tùng' },
          { k: 'vins', l: `3. Các VIN cùng Chiến dịch (${campaignItems.length}) & Audit` }
        ].map((t) => (
          <button key={t.k} type="button" className={`mb-fp-tab ${tab === t.k ? 'active' : ''}`} onClick={() => setTab(t.k)}>
            {t.l}
          </button>
        ))}
      </div>

      {tab === 'overview' && (
        <div className="mb-fp-grid-2">
          <div className="card">
            <h3 className="card-title" style={{ marginBottom: 12 }}>Thông số Chiến dịch Triệu hồi (Campaign Specs)</h3>
            <div className="mb-kv-grid">
              <div><div className="muted">Mã chiến dịch</div><strong className="mono">{campaign?.campaignCode || item?.campaignCode}</strong></div>
              <div><div className="muted">Trạng thái chiến dịch</div><span className={`badge ${campaign?.status === 'Closed' ? 'success' : 'warning'}`}>{campaign?.status || 'Open'}</span></div>
              <div style={{ gridColumn: '1 / -1' }}><div className="muted">Nội dung kỹ thuật</div><strong>{campaign?.title || 'Chiến dịch triệu hồi hãng'}</strong></div>
              <div><div className="muted">Phạm vi dòng xe</div><strong>{campaign?.modelScope || '—'}</strong></div>
              <div><div className="muted">Thời lượng tiêu chuẩn</div><strong className="tnum">{campaign?.estimatedMinutes || 60} phút (Miễn phí bảo hành hãng)</strong></div>
              <div><div className="muted">Mã bộ phụ tùng (Parts Kit)</div><strong className="mono">{campaign?.partsKitCode || 'N/A'}</strong></div>
              <div><div className="muted">Hạn chót chiến dịch</div><strong className="tnum">{fmtDate(campaign?.dueDate)}</strong></div>
              <div style={{ gridColumn: '1 / -1' }}>
                <div className="muted" style={{ marginBottom: 5 }}>Tỷ lệ hoàn thành khắc phục ({completionPct}%)</div>
                <div style={{ height: 10, background: '#f1f5f9', borderRadius: 99, overflow: 'hidden' }}>
                  <div style={{ width: `${Math.max(4, completionPct)}%`, height: '100%', background: 'var(--ok)', borderRadius: 99 }} />
                </div>
              </div>
            </div>
          </div>

          <div className="card">
            <h3 className="card-title" style={{ marginBottom: 12 }}>Thông tin VIN ảnh hưởng &amp; Trạng thái Đặt lịch KH</h3>
            {item ? (
              <div className="mb-kv-grid">
                <div><div className="muted">Số khung (VIN)</div><strong className="mono">{item.vin}</strong></div>
                <div><div className="muted">Biển số xe</div><strong className="mono">{item.plate || vehicleInfo?.plate || '—'}</strong></div>
                <div><div className="muted">Khách hàng</div><strong>{item.customerName}</strong></div>
                <div><div className="muted">Số điện thoại</div><strong className="mono">{item.phone}</strong></div>
                <div><div className="muted">Chi nhánh quản lý</div><strong>{item.dealerCode}</strong></div>
                <div><div className="muted">Trạng thái triệu hồi</div><div><span className={`badge ${stMeta.cls}`}>{stMeta.label}</span></div></div>
                <div><div className="muted">Thời điểm đặt lịch</div><strong className="tnum">{fmtDT(item.bookedAt)}</strong></div>
                <div><div className="muted">Thời điểm hoàn tất</div><strong className="tnum">{fmtDT(item.completedAt)}</strong></div>
                {vehicleInfo && (
                  <>
                    <div><div className="muted">Dòng xe / Năm SX</div><strong>{vehicleInfo.brand} {vehicleInfo.model} ({vehicleInfo.modelYear})</strong></div>
                    <div><div className="muted">Odo gần nhất / Bảo hành</div><strong className="tnum">{Number(vehicleInfo.odometerLast || 0).toLocaleString('vi-VN')} km · {fmtDate(vehicleInfo.warrantyEndDate)}</strong></div>
                  </>
                )}
                {linkedAppt && (
                  <div style={{ gridColumn: '1 / -1', padding: 10, borderRadius: 8, background: '#f0f9ff', border: '1px solid var(--info-border)' }}>
                    <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 8 }}>
                      <div>
                        <strong className="mono">{linkedAppt.code}</strong> · Hẹn lúc <strong>{fmtDT(linkedAppt.preferredAt)}</strong> · Khoang <strong>{linkedAppt.bayCode || '—'}</strong> · KTV <strong>{linkedAppt.engineer || '—'}</strong>
                      </div>
                      <StatusBadge status={linkedAppt.status} />
                    </div>
                  </div>
                )}
              </div>
            ) : (
              <div className="muted">Chiến dịch này chưa có bản ghi VIN chi tiết. Chọn VIN ở tab 3 để xem trạng thái đặt hẹn từng xe.</div>
            )}
          </div>
        </div>
      )}

      {tab === 'workshop' && (
        <div className="mb-fp-grid-2">
          <div className="card">
            <h3 className="card-title" style={{ marginBottom: 12 }}>
              {item?.status === 'PendingContact'
                ? 'Đặt lịch Khoang Xưởng cho VIN Triệu hồi'
                : 'Điều chỉnh Phân bổ Khoang & Kỹ thuật viên'}
            </h3>
            {!item ? (
              <div className="muted">Chọn một VIN thuộc chiến dịch ở tab 3 để đặt lịch khoang xưởng.</div>
            ) : item.status === 'Completed' ? (
              <div className="flash ok">
                <span>✓ VIN {item.vin} đã hoàn tất khắc phục triệu hồi lúc {fmtDT(item.completedAt)}.</span>
              </div>
            ) : (
              <form onSubmit={item.status === 'PendingContact' ? handleBookRecall : handleReassignBay}>
                <div className="form-grid">
                  {item.status === 'PendingContact' && (
                    <div>
                      <label>Thời gian hẹn vào xưởng *</label>
                      <input
                        type="datetime-local"
                        required
                        value={bookForm.preferredAt}
                        onChange={(e) => setBookForm({ ...bookForm, preferredAt: e.target.value })}
                      />
                    </div>
                  )}
                  <div>
                    <label>Chi nhánh Xưởng</label>
                    <select value={bookForm.dealerCode} onChange={(e) => setBookForm({ ...bookForm, dealerCode: e.target.value })}>
                      {dealers.length === 0 && <option value="VN001">VN001 - Cầu Giấy</option>}
                      {dealers.map((d) => <option key={d.code} value={d.code}>{d.code} — {d.name}</option>)}
                    </select>
                  </div>
                  <div>
                    <label>Khoang dịch vụ sẵn sàng *</label>
                    <select required value={bookForm.bayCode} onChange={(e) => setBookForm({ ...bookForm, bayCode: e.target.value })}>
                      <option value="">-- Chọn khoang --</option>
                      {bays.filter((b) => b.active && b.maintenanceStatus === 'Ready').map((b) => (
                        <option key={b.code} value={b.code}>{b.code} — {b.name} ({b.bayType})</option>
                      ))}
                    </select>
                  </div>
                  <div>
                    <label>Kỹ thuật viên phụ trách</label>
                    <select value={bookForm.engineer} onChange={(e) => setBookForm({ ...bookForm, engineer: e.target.value })}>
                      <option value="">-- Chọn KTV --</option>
                      {engineers.filter((x) => x.active).map((x) => (
                        <option key={x.code} value={x.name}>{x.code} — {x.name} ({x.skillLevel})</option>
                      ))}
                    </select>
                  </div>
                  <div style={{ gridColumn: '1 / -1' }}>
                    <label>Ghi chú tiếp nhận / Kỹ thuật triệu hồi</label>
                    <textarea
                      rows={2}
                      value={bookForm.note}
                      onChange={(e) => setBookForm({ ...bookForm, note: e.target.value })}
                      placeholder="Ưu tiên chuẩn bị bộ phụ tùng triệu hồi và kiểm tra an toàn..."
                    />
                  </div>
                </div>
                <div style={{ marginTop: 14, display: 'flex', gap: 8, flexWrap: 'wrap' }}>
                  <button type="submit" className="btn sm" disabled={saving}>
                    {saving ? 'Đang xử lý...' : item.status === 'PendingContact' ? 'Tạo Lịch hẹn Xưởng & Gán Khoang' : 'Cập nhật Khoang & KTV'}
                  </button>
                  <button type="button" className="btn sm success" disabled={saving} onClick={handleCompleteRecall}>
                    ✓ Đánh dấu Đã khắc phục xong
                  </button>
                </div>
              </form>
            )}
          </div>

          <div className="card">
            <h3 className="card-title" style={{ marginBottom: 12 }}>Kiểm tra Sẵn sàng Phụ tùng (Parts Readiness)</h3>
            <div className="mb-kv-grid" style={{ marginBottom: 12 }}>
              <div><div className="muted">Mã bộ Kit Triệu hồi</div><strong className="mono">{campaign?.partsKitCode || recallCatalog?.partsKitCode || 'RECALL-KIT'}</strong></div>
              <div>
                <div className="muted">Trạng thái Kho phụ tùng</div>
                <span className={`badge ${linkedAppt?.partsPreCheckStatus === 'ShortageRisk' ? 'danger' : 'success'}`}>
                  {linkedAppt?.partsPreCheckStatus || 'Ready (Đủ tồn kho)'}
                </span>
              </div>
              <div><div className="muted">Gói công chuẩn</div><strong>{recallCatalog?.name || 'Khắc phục chiến dịch triệu hồi hãng'}</strong></div>
              <div><div className="muted">Chi phí khách hàng</div><strong style={{ color: 'var(--ok)' }}>0 đ (Hãng chi trả 100%)</strong></div>
            </div>
            <div style={{ display: 'flex', flexDirection: 'column', gap: 8 }}>
              {[
                { key: 'kitAllocated', label: `Đã giữ riêng bộ phụ tùng ${campaign?.partsKitCode || 'Kit Triệu hồi'} theo số VIN` },
                { key: 'serialVerified', label: 'Đã đối chiếu mã lô & số serial phụ tùng thay thế hợp lệ' },
                { key: 'tsbReviewed', label: 'Kỹ thuật viên đã nhận tài liệu hướng dẫn kỹ thuật (TSB) của hãng' },
                { key: 'warrantyClaimReady', label: 'Đã mở hồ sơ quyết toán bảo hành triệu hồi điện tử với nhà sản xuất' }
              ].map((c) => (
                <label
                  key={c.key}
                  style={{
                    display: 'flex', alignItems: 'center', gap: 10, padding: '8px 10px',
                    borderRadius: 8, border: '1px solid var(--border)',
                    background: partsCheck[c.key] ? 'var(--ok-bg)' : '#f8fafc', cursor: 'pointer', margin: 0
                  }}
                >
                  <input
                    type="checkbox"
                    checked={partsCheck[c.key]}
                    onChange={(e) => setPartsCheck((p) => ({ ...p, [c.key]: e.target.checked }))}
                  />
                  <span style={{ fontSize: 12.8 }}>{c.label}</span>
                </label>
              ))}
            </div>
          </div>
        </div>
      )}

      {tab === 'vins' && (
        <div style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
          <div className="card">
            <h3 className="card-title" style={{ marginBottom: 12 }}>
              Danh sách VIN thuộc Chiến dịch {campaign?.campaignCode || item?.campaignCode} ({campaignItems.length})
            </h3>
            <div className="table-wrap" data-no-row-detail="true">
              <table>
                <thead>
                  <tr>
                    <th>Số khung VIN</th>
                    <th>Khách hàng / SĐT</th>
                    <th>Biển số</th>
                    <th>Lịch hẹn Xưởng</th>
                    <th>Trạng thái</th>
                    <th>Thao tác</th>
                  </tr>
                </thead>
                <tbody>
                  {campaignItems.length === 0 && (
                    <tr><td colSpan={6} className="muted">Chưa có VIN nào thuộc chiến dịch này.</td></tr>
                  )}
                  {campaignItems.map((it) => {
                    const m = RECALL_STATUS_META[it.status] || { label: it.status, cls: 'secondary' };
                    return (
                      <tr
                        key={it.id}
                        data-no-row-detail="true"
                        onClick={() => navigate(`/recalls/${encodeURIComponent(it.id)}`, { state: { recallItem: it, campaign } })}
                        style={{ cursor: 'pointer', background: item && it.id === item.id ? '#eff6ff' : undefined }}
                      >
                        <td className="mono"><strong>{it.vin}</strong></td>
                        <td><strong>{it.customerName}</strong><div className="muted mono">{it.phone}</div></td>
                        <td className="mono">{it.plate || '—'}</td>
                        <td>{it.appointmentCode ? <span className="badge primary mono">{it.appointmentCode}</span> : <span className="muted">Chưa đặt</span>}</td>
                        <td><span className={`badge ${m.cls}`}>{m.label}</span></td>
                        <td onClick={(e) => e.stopPropagation()}>
                          <button
                            type="button"
                            className="btn xs ghost"
                            onClick={() => navigate(`/recalls/${encodeURIComponent(it.id)}`, { state: { recallItem: it, campaign } })}
                          >
                            Chi tiết →
                          </button>
                        </td>
                      </tr>
                    );
                  })}
                </tbody>
              </table>
            </div>
          </div>

          <div className="card">
            <h3 className="card-title" style={{ marginBottom: 12 }}>
              Nhật ký Lệnh Xưởng &amp; Audit ({(linkedAppt?.auditLogs || []).length})
            </h3>
            <div className="table-wrap" data-no-row-detail="true">
              <table>
                <thead><tr><th>Thời điểm</th><th>Hành động</th><th>Trạng thái</th><th>Người thực hiện</th><th>Chi tiết</th></tr></thead>
                <tbody>
                  {(linkedAppt?.auditLogs || []).length === 0 && (
                    <tr><td colSpan={5} className="muted">Chưa có nhật ký kiểm toán lịch hẹn liên kết.</td></tr>
                  )}
                  {(linkedAppt?.auditLogs || []).map((l) => (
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
