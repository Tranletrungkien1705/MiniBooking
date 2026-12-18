import React, { useCallback, useEffect, useMemo, useState } from 'react';
import { api, fmtDT, fmtMoney } from '../api';
import { Icon, Modal } from './UiKit';

const MATCH_REASON_LABEL = {
  phone: 'Trùng SĐT chuẩn hóa',
  plateNumber: 'Trùng Biển số xe',
  email: 'Trùng Email',
  vin: 'Trùng Số khung (VIN)',
  nameSimilarity: 'Tên khách hàng tương đồng'
};

const COMPARE_FIELDS = [
  { key: 'fullName', label: 'Họ và tên khách hàng' },
  { key: 'phone', label: 'Số điện thoại' },
  { key: 'email', label: 'Email' },
  { key: 'plate', label: 'Biển số xe' },
  { key: 'vin', label: 'Số khung (VIN)' },
  { key: 'tier', label: 'Hạng thành viên' },
  { key: 'customerType', label: 'Phân loại KH' },
  { key: 'brand', label: 'Hãng xe' },
  { key: 'model', label: 'Dòng xe' },
  { key: 'fuelType', label: 'Nhiên liệu' },
  { key: 'preferredChannel', label: 'Kênh ưu tiên' },
  { key: 'odometerLast', label: 'Số ODO gần nhất (km)' }
];

function parseEnrichedMeta(raw) {
  if (!raw) return null;
  if (typeof raw === 'object') return raw;
  try {
    return JSON.parse(raw);
  } catch (err) {
    console.warn('[MiniBooking] parseEnrichedMeta failed:', err?.message || err);
    return null;
  }
}

export function EnrichCompanyButton({ customerId, customerName, initialEnrichedJson, onEnriched, onToast, size = 'xs' }) {
  const [busy, setBusy] = useState(false);
  const [meta, setMeta] = useState(() => parseEnrichedMeta(initialEnrichedJson));

  useEffect(() => {
    setMeta(parseEnrichedMeta(initialEnrichedJson));
  }, [initialEnrichedJson, customerId]);

  const handleEnrich = async () => {
    if (!customerId || busy) return;
    setBusy(true);
    try {
      const res = await api(`/api/v1/customers/${customerId}/enrich`, {
        method: 'POST',
        body: { source: 'VinaCore-GeoTelco-CRM', upgradeTierIfEligible: true }
      });
      setMeta(res.enrichment || null);
      onToast?.(true, `Đã làm giàu hồ sơ ${customerName || `#${customerId}`}: ${res.enrichment?.plateProvince || 'VN'} · ${res.enrichment?.carrier || 'Di động'} · Hạng ${res.enrichment?.recommendedDealerTier || 'Standard'}`);
      onEnriched?.(res);
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') onToast?.(false, e.message);
    } finally {
      setBusy(false);
    }
  };

  return (
    <div style={{ display: 'inline-flex', flexDirection: 'column', gap: 4, alignItems: 'flex-start' }}>
      <button type="button" className={`btn ${size} ghost`} onClick={handleEnrich} disabled={busy}>
        <Icon name="shield" size={12} /> {busy ? 'Đang làm giàu...' : meta ? 'Cập nhật làm giàu' : 'Làm giàu dữ liệu'}
      </button>
      {meta && (
        <div style={{ display: 'flex', gap: 4, flexWrap: 'wrap' }}>
          {meta.carrier && <span className="badge info">{meta.carrier}</span>}
          {meta.plateProvince && <span className="badge primary">{meta.plateProvince} · {meta.region}</span>}
          {meta.recommendedDealerTier && <span className="badge purple">Hạng {meta.recommendedDealerTier}</span>}
          {meta.lifetimeSpendVnd > 0 && <span className="badge success">{fmtMoney(meta.lifetimeSpendVnd)}</span>}
        </div>
      )}
    </div>
  );
}

export function SelectWinnerField({ fieldKey, label, members, survivorId, selectedValue, onSelectValue }) {
  const uniqueValues = useMemo(() => {
    const seen = new Set();
    const list = [];
    for (const m of members) {
      const raw = m[fieldKey];
      const val = raw === null || raw === undefined ? '' : String(raw).trim();
      if (!val || seen.has(val)) continue;
      seen.add(val);
      list.push({ memberId: m.id, customerCode: m.customerCode, value: val, isSurvivor: m.id === survivorId });
    }
    return list;
  }, [members, fieldKey, survivorId]);

  const hasDiff = uniqueValues.length > 1;

  return (
    <tr style={hasDiff ? { background: '#fffbeb' } : undefined}>
      <td style={{ fontWeight: 600, minWidth: 150 }}>
        <div>{label}</div>
        {hasDiff && <span className="badge warning" style={{ marginTop: 2 }}>Khác nhau</span>}
      </td>
      <td>
        <div style={{ display: 'flex', flexDirection: 'column', gap: 6 }}>
          {uniqueValues.length === 0 ? (
            <span className="muted">— Trống —</span>
          ) : (
            <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap' }}>
              {uniqueValues.map((opt) => {
                const active = String(selectedValue ?? '').trim() === opt.value;
                return (
                  <button
                    key={`${fieldKey}-${opt.memberId}-${opt.value}`}
                    type="button"
                    className={`btn xs ${active ? '' : 'ghost'}`}
                    onClick={() => onSelectValue(fieldKey, opt.value)}
                    style={{ textAlign: 'left', whiteSpace: 'normal' }}
                  >
                    <span className="mono" style={{ opacity: 0.8 }}>[{opt.customerCode}]</span> {opt.value}
                  </button>
                );
              })}
            </div>
          )}
          <input
            value={selectedValue ?? ''}
            onChange={(e) => onSelectValue(fieldKey, e.target.value)}
            placeholder={`Giá trị giữ lại cho ${label.toLowerCase()}...`}
            style={{ fontSize: 12.5, padding: '5px 8px' }}
          />
        </div>
      </td>
    </tr>
  );
}

export function SideBySideMergeModal({ cluster, onClose, onMerged, onToast, onEnriched }) {
  const [survivorId, setSurvivorId] = useState(cluster?.suggestedSurvivorId || cluster?.members?.[0]?.id || 0);
  const [fieldOverrides, setFieldOverrides] = useState({});
  const [merging, setMerging] = useState(false);

  const members = cluster?.members || [];
  const survivor = useMemo(() => members.find((m) => m.id === survivorId) || members[0], [members, survivorId]);

  useEffect(() => {
    if (!survivor) return;
    const initial = {};
    for (const f of COMPARE_FIELDS) {
      const val = survivor[f.key];
      initial[f.key] = val === null || val === undefined ? '' : String(val);
    }
    setFieldOverrides(initial);
  }, [survivor]);

  if (!cluster) return null;

  const duplicateIds = members.filter((m) => m.id !== survivorId).map((m) => m.id);
  const totalLinkedAppointments = members.reduce((s, m) => s + Number(m.appointmentCount || 0), 0);
  const totalLinkedWaitlist = members.reduce((s, m) => s + Number(m.waitlistCount || 0), 0);
  const totalLinkedRecalls = members.reduce((s, m) => s + Number(m.recallCount || 0), 0);

  const handleFieldSelect = (key, val) => {
    setFieldOverrides((prev) => ({ ...prev, [key]: val }));
  };

  const handleConfirmMerge = async () => {
    if (!survivorId || duplicateIds.length === 0 || merging) return;
    setMerging(true);
    try {
      const res = await api('/api/v1/customers/merge', {
        method: 'POST',
        body: {
          survivorId,
          duplicateIds,
          fieldOverrides
        }
      });
      const rel = res.relinkedCounts || {};
      onToast?.(true, `Đã gộp ${duplicateIds.length} hồ sơ trùng vào ${res.survivor?.customerCode || survivor?.customerCode} (Liên kết lại: ${rel.appointments ?? 0} lịch hẹn, ${rel.waitlist ?? 0} waitlist, ${rel.recalls ?? 0} recall).`);
      onMerged?.(res);
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') onToast?.(false, e.message);
    } finally {
      setMerging(false);
    }
  };

  return (
    <Modal
      wide
      title={`So sánh & Gộp hồ sơ trùng (${cluster.memberCount} bản ghi · Độ tin cậy ${Math.round((cluster.confidenceScore || 0.8) * 100)}%)`}
      onClose={onClose}
      footer={
        <>
          <button type="button" className="btn gray sm" onClick={onClose}>Quay lại</button>
          <button type="button" className="btn sm" onClick={handleConfirmMerge} disabled={merging || duplicateIds.length === 0}>
            {merging ? 'Đang gộp giao dịch...' : `Xác nhận Gộp ${duplicateIds.length} hồ sơ vào ${survivor?.customerCode || ''}`}
          </button>
        </>
      }
    >
      <div style={{ display: 'grid', gap: 14 }}>
        <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap', alignItems: 'center' }}>
          <span className="muted" style={{ fontWeight: 600 }}>Lý do khớp:</span>
          {(cluster.matchReasons || []).map((r) => (
            <span key={r} className="badge info">{MATCH_REASON_LABEL[r] || r}</span>
          ))}
          <span className="badge secondary">
            Liên kết: {totalLinkedAppointments} lịch hẹn · {totalLinkedWaitlist} waitlist · {totalLinkedRecalls} recall
          </span>
        </div>

        <div className="form-grid">
          {members.map((m) => {
            const isWin = m.id === survivorId;
            return (
              <div
                key={m.id}
                className="card"
                style={{
                  marginBottom: 0,
                  borderColor: isWin ? 'var(--brand)' : 'var(--border)',
                  background: isWin ? 'var(--brand-soft)' : '#fff'
                }}
              >
                <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', gap: 8, flexWrap: 'wrap' }}>
                  <div>
                    <div style={{ display: 'flex', alignItems: 'center', gap: 6, flexWrap: 'wrap' }}>
                      <strong className="mono">{m.customerCode}</strong>
                      {isWin ? <span className="badge success">Hồ sơ chính (Giữ lại)</span> : <span className="badge warning">Sẽ gộp &amp; lưu trữ</span>}
                    </div>
                    <div style={{ fontWeight: 700, marginTop: 4 }}>{m.fullName}</div>
                    <div className="muted mono" style={{ fontSize: 12 }}>{m.phone} · {m.plate || 'Chưa có biển'}</div>
                    {m.email && <div className="muted" style={{ fontSize: 11.5 }}>{m.email}</div>}
                    <div className="muted" style={{ fontSize: 11.5, marginTop: 4 }}>
                      Lịch hẹn: <strong>{m.appointmentCount}</strong> {m.sampleAppointmentCodes?.length > 0 ? `(${m.sampleAppointmentCodes.join(', ')})` : ''}
                    </div>
                  </div>
                  <div style={{ display: 'flex', flexDirection: 'column', gap: 6, alignItems: 'flex-end' }}>
                    {!isWin && (
                      <button type="button" className="btn xs ghost" onClick={() => setSurvivorId(m.id)}>
                        Chọn làm hồ sơ chính
                      </button>
                    )}
                    <EnrichCompanyButton
                      customerId={m.id}
                      customerName={m.fullName}
                      initialEnrichedJson={m.enrichedMetadataJson}
                      onToast={onToast}
                      onEnriched={onEnriched}
                    />
                  </div>
                </div>
              </div>
            );
          })}
        </div>

        <div className="table-wrap">
          <table data-no-row-detail="true">
            <thead>
              <tr>
                <th>Trường dữ liệu</th>
                <th>Chọn giá trị chiến thắng (Winner Field) hoặc chỉnh sửa trực tiếp</th>
              </tr>
            </thead>
            <tbody>
              {COMPARE_FIELDS.map((f) => (
                <SelectWinnerField
                  key={f.key}
                  fieldKey={f.key}
                  label={f.label}
                  members={members}
                  survivorId={survivorId}
                  selectedValue={fieldOverrides[f.key] ?? ''}
                  onSelectValue={handleFieldSelect}
                />
              ))}
            </tbody>
          </table>
        </div>
      </div>
    </Modal>
  );
}

export function DuplicateScannerBanner({ refreshKey, onOpenScanner, onToast }) {
  const [scan, setScan] = useState(null);
  const [loading, setLoading] = useState(false);

  const loadScan = useCallback(async () => {
    setLoading(true);
    try {
      const res = await api('/api/v1/customers/duplicates');
      setScan(res);
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') console.warn('[MiniBooking] duplicate scan error:', e.message);
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    loadScan();
  }, [loadScan, refreshKey]);

  const clusterCount = scan?.clusterCount ?? 0;
  const dupCount = scan?.totalDuplicateRecords ?? 0;

  if (!loading && clusterCount === 0) return null;

  return (
    <div
      style={{
        display: 'flex',
        flexWrap: 'wrap',
        alignItems: 'center',
        justifyContent: 'space-between',
        gap: 10,
        padding: '10px 14px',
        marginBottom: 12,
        borderRadius: 10,
        border: '1px solid var(--warn-border)',
        background: 'var(--warn-bg)'
      }}
    >
      <div style={{ display: 'flex', alignItems: 'center', gap: 10, flexWrap: 'wrap' }}>
        <span className="badge warning">Cảnh báo Trùng lặp CRM</span>
        <span style={{ fontSize: 13, fontWeight: 600, color: '#92400e' }}>
          {loading
            ? 'Đang quét hồ sơ khách hàng trùng lặp...'
            : `Phát hiện ${clusterCount} cụm khách hàng trùng (${dupCount} hồ sơ dư thừa) theo SĐT / Biển số / Email / Tên.`}
        </span>
      </div>
      <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap' }}>
        <button
          type="button"
          className="btn xs ghost"
          onClick={() => { loadScan(); onToast?.(true, 'Đã quét lại danh sách trùng lặp khách hàng.'); }}
        >
          Quét lại
        </button>
        <button type="button" className="btn xs warning" onClick={() => onOpenScanner(scan)}>
          Xem &amp; Gộp trùng lặp ({clusterCount})
        </button>
      </div>
    </div>
  );
}

export function DuplicateMergeModal({ open, onClose, onToast, onMergedSuccess }) {
  const [loading, setLoading] = useState(false);
  const [data, setData] = useState({ clusters: [], recentAudits: [], totalCustomersScanned: 0, clusterCount: 0 });
  const [selectedCluster, setSelectedCluster] = useState(null);
  const [tab, setTab] = useState('clusters'); // 'clusters' | 'audits'

  const loadDuplicates = useCallback(async () => {
    if (!open) return;
    setLoading(true);
    try {
      const res = await api('/api/v1/customers/duplicates');
      setData(res);
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') onToast?.(false, e.message);
    } finally {
      setLoading(false);
    }
  }, [open, onToast]);

  useEffect(() => {
    loadDuplicates();
  }, [loadDuplicates]);

  if (!open) return null;

  if (selectedCluster) {
    return (
      <SideBySideMergeModal
        cluster={selectedCluster}
        onClose={() => setSelectedCluster(null)}
        onToast={onToast}
        onEnriched={() => loadDuplicates()}
        onMerged={() => {
          setSelectedCluster(null);
          loadDuplicates();
          onMergedSuccess?.();
        }}
      />
    );
  }

  return (
    <Modal
      wide
      title="Quét Trùng lặp, Gộp Hồ sơ & Làm giàu Dữ liệu Khách hàng (CRM)"
      onClose={onClose}
      footer={
        <>
          <button type="button" className="btn ghost sm" onClick={loadDuplicates} disabled={loading}>
            {loading ? 'Đang quét...' : 'Quét lại dữ liệu'}
          </button>
          <button type="button" className="btn gray sm" onClick={onClose}>Đóng</button>
        </>
      }
    >
      <div style={{ display: 'grid', gap: 12 }}>
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 8 }}>
          <div className="mb-fp-tabs" style={{ borderBottom: 'none', paddingBottom: 0 }}>
            <button type="button" className={`mb-fp-tab ${tab === 'clusters' ? 'active' : ''}`} onClick={() => setTab('clusters')}>
              Cụm trùng lặp ({data.clusterCount ?? 0})
            </button>
            <button type="button" className={`mb-fp-tab ${tab === 'audits' ? 'active' : ''}`} onClick={() => setTab('audits')}>
              Lịch sử đã gộp ({(data.recentAudits || []).length})
            </button>
          </div>
          <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap' }}>
            <span className="badge info">Đã quét: {data.totalCustomersScanned ?? 0} KH</span>
            <span className="badge warning">Bản ghi trùng: {data.totalDuplicateRecords ?? 0}</span>
          </div>
        </div>

        {loading && <div className="muted">Đang phân tích SĐT chuẩn hóa, biển số, email và độ tương đồng tên...</div>}

        {tab === 'clusters' && !loading && (
          <div style={{ display: 'grid', gap: 10 }}>
            {(data.clusters || []).length === 0 ? (
              <div className="card" style={{ marginBottom: 0, textAlign: 'center' }}>
                <strong>Không còn cụm hồ sơ khách hàng trùng lặp.</strong>
                <div className="muted" style={{ marginTop: 4 }}>Toàn bộ lịch hẹn, waitlist và recall đã được chuẩn hóa.</div>
              </div>
            ) : (
              (data.clusters || []).map((cl) => (
                <div key={cl.clusterId} className="card" style={{ marginBottom: 0, padding: '12px 14px' }}>
                  <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', gap: 10, flexWrap: 'wrap', marginBottom: 8 }}>
                    <div>
                      <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap', alignItems: 'center' }}>
                        <strong className="mono">{cl.clusterId}</strong>
                        <span className="badge warning">{cl.memberCount} hồ sơ trùng</span>
                        <span className="badge success">Tin cậy {Math.round((cl.confidenceScore || 0.8) * 100)}%</span>
                        {(cl.matchReasons || []).map((r) => (
                          <span key={r} className="badge info">{MATCH_REASON_LABEL[r] || r}</span>
                        ))}
                      </div>
                      <div className="muted" style={{ fontSize: 12, marginTop: 3 }}>
                        Khác biệt: {(cl.differingFields || []).join(', ') || 'Không đáng kể'} · Tổng liên kết: <strong>{cl.totalLinkedRecords}</strong> nghiệp vụ
                      </div>
                    </div>
                    <button type="button" className="btn sm" onClick={() => setSelectedCluster(cl)}>
                      So sánh &amp; Gộp →
                    </button>
                  </div>

                  <div className="table-wrap">
                    <table data-no-row-detail="true">
                      <thead>
                        <tr>
                          <th>Mã KH</th>
                          <th>Họ và tên</th>
                          <th>SĐT</th>
                          <th>Biển số / VIN</th>
                          <th>Hạng / ODO</th>
                          <th>Liên kết</th>
                          <th>Làm giàu (Enrich)</th>
                        </tr>
                      </thead>
                      <tbody>
                        {(cl.members || []).map((m) => (
                          <tr key={m.id}>
                            <td>
                              <div className="mono" style={{ fontWeight: 700 }}>{m.customerCode}</div>
                              {m.id === cl.suggestedSurvivorId && <span className="badge primary">Đề xuất giữ</span>}
                            </td>
                            <td>
                              <div><strong>{m.fullName}</strong></div>
                              <div className="muted" style={{ fontSize: 11 }}>{m.email || '—'}</div>
                            </td>
                            <td className="mono">{m.phone}</td>
                            <td>
                              <div className="mono">{m.plate || '—'}</div>
                              <div className="muted mono" style={{ fontSize: 11 }}>{m.vin || '—'}</div>
                            </td>
                            <td className="tnum">
                              <div><span className="badge secondary">{m.tier}</span></div>
                              <div className="muted" style={{ fontSize: 11 }}>{Number(m.odometerLast || 0).toLocaleString('vi-VN')} km</div>
                            </td>
                            <td className="tnum" style={{ fontSize: 12 }}>
                              {m.appointmentCount} hẹn · {m.waitlistCount} chờ · {m.recallCount} recall
                            </td>
                            <td>
                              <EnrichCompanyButton
                                customerId={m.id}
                                customerName={m.fullName}
                                initialEnrichedJson={m.enrichedMetadataJson}
                                onToast={onToast}
                                onEnriched={loadDuplicates}
                              />
                            </td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  </div>
                </div>
              ))
            )}
          </div>
        )}

        {tab === 'audits' && !loading && (
          <div className="table-wrap">
            <table data-no-row-detail="true">
              <thead>
                <tr>
                  <th>Thời gian (UTC)</th>
                  <th>Survivor ID</th>
                  <th>Merged IDs</th>
                  <th>Liên kết lại</th>
                  <th>Người thực hiện</th>
                </tr>
              </thead>
              <tbody>
                {(data.recentAudits || []).length === 0 && (
                  <tr><td colSpan={5} className="muted">Chưa có lịch sử gộp hồ sơ nào.</td></tr>
                )}
                {(data.recentAudits || []).map((a) => (
                  <tr key={a.id}>
                    <td className="tnum">{fmtDT(a.mergedAtUtc)}</td>
                    <td className="mono">#{a.survivorId}</td>
                    <td className="mono">{a.mergedIdsJson}</td>
                    <td className="mono" style={{ fontSize: 11.5 }}>{a.relinkedCountsJson}</td>
                    <td>{a.mergedBy}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </div>
    </Modal>
  );
}

export default DuplicateMergeModal;
