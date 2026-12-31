import React, { useEffect, useRef, useState } from 'react';
import { api, fmtDT, fmtMoney } from '../api';
import { StatePipeline, StatusBadge } from '../components/UiKit';
import { PUBLIC_LOOKUP_DENIED, publicLookupIntent, acceptsPublicLookup, createPublicLookupOwner } from './portalLookupIntent.mjs';
import './portal-lookup.css';

export default function PortalPage({ onToast }) {
  const [catalog, setCatalog] = useState({ dealers: [], services: [] });
  const [slots, setSlots] = useState([]);
  const [date, setDate] = useState(() => new Date(Date.now() + 86400000).toISOString().slice(0, 10));
  const [selectedHour, setSelectedHour] = useState('09:00');
  const [form, setForm] = useState({
    customerName: '', phone: '', plate: '', vin: '',
    dealerCode: 'VN001', serviceCode: 'BD-10K', serviceType: 'Bảo dưỡng 10.000 km',
    note: ''
  });
  const [bookedResult, setBookedResult] = useState(null);

  const [lookupCode, setLookupCodeValue] = useState('');
  const [phoneLast4, setPhoneLast4Value] = useState('');
  const [lookupResult, setLookupResult] = useState(null);
  const [lookupState, setLookupState] = useState('idle');
  const lookupOwner = useRef(null);
  if (!lookupOwner.current) lookupOwner.current = createPublicLookupOwner();

  // Invalidate synchronously on both user edits and the existing booking receipt's
  // lookup-field setters. Do not change booking submission or availability semantics.
  const resetLookup = () => {
    lookupOwner.current.invalidate();
    setLookupResult(null);
    setLookupState('idle');
  };
  const setLookupCode = (value) => { resetLookup(); setLookupCodeValue(typeof value === 'string' ? value : ''); };
  const setPhoneLast4 = (value) => { resetLookup(); setPhoneLast4Value(typeof value === 'string' ? value : ''); };
  useEffect(() => () => lookupOwner.current.invalidate(), []);

  useEffect(() => {
    api('/api/v1/public/catalog', { public: true })
      .then((c) => setCatalog(c))
      .catch(() => {});
  }, []);

  useEffect(() => {
    const qs = new URLSearchParams({ date, dealer: form.dealerCode, serviceCode: form.serviceCode });
    api(`/api/slots?${qs}`, { public: true })
      .then((s) => setSlots(s.hours || []))
      .catch(() => {});
  }, [date, form.dealerCode, form.serviceCode]);

  const submitBooking = async (e) => {
    e.preventDefault();
    try {
      const preferredAt = `${date}T${selectedHour}:00`;
      const res = await api('/api/book', { method: 'POST', public: true, body: { ...form, preferredAt, channelCode: 'Portal' } });
      setBookedResult(res);
      setLookupCode(res.code);
      setPhoneLast4(form.phone.slice(-4));
      onToast(true, `Đặt lịch thành công! Mã hẹn của bạn: ${res.code}`);
    } catch (err) {
      onToast(false, err.message);
    }
  };

  const lookupIntent = publicLookupIntent(lookupCode, phoneLast4);
  const doLookup = async (e) => {
    e.preventDefault();
    const intent = publicLookupIntent(lookupCode, phoneLast4);
    const owner = lookupOwner.current;
    const ticket = owner.begin();
    setLookupResult(null);
    if (!intent) { setLookupState('invalid'); return; }
    setLookupState('loading');
    try {
      const qs = '?phoneLast4=' + encodeURIComponent(intent.phoneLast4);
      const res = await api('/api/book/' + encodeURIComponent(intent.code) + qs, { public: true, cache: 'no-store', noReplay: true });
      if (!owner.isCurrent(ticket)) return;
      if (!acceptsPublicLookup(intent, res)) { setLookupState('unverified'); return; }
      setLookupResult(res);
      setLookupState('ready');
    } catch {
      if (!owner.isCurrent(ticket)) return;
      setLookupState('unverified');
    }
  };

  return (
    <div className="charts-grid">
      <div className="card">
        <div className="card-header">
          <div>
            <h3 className="card-title">Đặt lịch hẹn Dịch vụ Trực tuyến (Khách hàng)</h3>
            <div className="muted">Kiểm tra khung giờ trống theo loại khoang thực tế</div>
          </div>
        </div>

        <form onSubmit={submitBooking} style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
          <div className="form-grid">
            <div><label>Họ tên khách hàng *</label><input required value={form.customerName} onChange={(e) => setForm({ ...form, customerName: e.target.value })} placeholder="Nguyễn Văn An" /></div>
            <div><label>Số điện thoại *</label><input required value={form.phone} onChange={(e) => setForm({ ...form, phone: e.target.value })} placeholder="0903112233" /></div>
            <div><label>Biển số xe</label><input value={form.plate} onChange={(e) => setForm({ ...form, plate: e.target.value })} placeholder="30K-688.88" /></div>
            <div><label>Số khung (VIN)</label><input value={form.vin} onChange={(e) => setForm({ ...form, vin: e.target.value })} placeholder="Tùy chọn" /></div>
            <div>
              <label>Chọn Chi nhánh Xưởng</label>
              <select value={form.dealerCode} onChange={(e) => setForm({ ...form, dealerCode: e.target.value })}>
                {(catalog.dealers.length ? catalog.dealers : [{ code: 'VN001', name: 'Xưởng 3S Cầu Giấy' }]).map((d) => (
                  <option key={d.code} value={d.code}>{d.code} — {d.name}</option>
                ))}
              </select>
            </div>
            <div>
              <label>Gói dịch vụ</label>
              <select value={form.serviceCode} onChange={(e) => {
                const s = catalog.services.find((x) => x.serviceCode === e.target.value);
                setForm({ ...form, serviceCode: e.target.value, serviceType: s ? s.name : form.serviceType });
              }}>
                {(catalog.services.length ? catalog.services : [{ serviceCode: 'BD-10K', name: 'Bảo dưỡng 10.000 km', stdDurationMinutes: 60, estimatedTotalCost: 1850000 }]).map((s) => (
                  <option key={s.serviceCode} value={s.serviceCode}>{s.name} ({s.stdDurationMinutes}p · {fmtMoney(s.estimatedTotalCost)})</option>
                ))}
              </select>
            </div>
            <div><label>Ngày hẹn mong muốn</label><input type="date" value={date} onChange={(e) => setDate(e.target.value)} /></div>
            <div><label>Khung giờ đã chọn</label><input readOnly value={selectedHour} /></div>
          </div>

          <div>
            <label>Chọn khung giờ còn chỗ ({date})</label>
            <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fill, minmax(92px, 1fr))', gap: 6 }}>
              {slots.map((s) => {
                const full = s.available <= 0;
                const active = selectedHour === s.hour;
                return (
                  <button
                    key={s.hour}
                    type="button"
                    disabled={full}
                    onClick={() => setSelectedHour(s.hour)}
                    className={`btn sm ${active ? '' : 'ghost'}`}
                    style={{ flexDirection: 'column', gap: 1, padding: '6px 4px' }}
                  >
                    <strong>{s.hour}</strong>
                    <span style={{ fontSize: 10 }}>{full ? 'Kín chỗ' : `Còn ${s.available}`}</span>
                  </button>
                );
              })}
            </div>
          </div>

          <div><label>Yêu cầu cụ thể</label><textarea rows={2} value={form.note} onChange={(e) => setForm({ ...form, note: e.target.value })} placeholder="Mô tả tình trạng xe..." /></div>

          <button type="submit" className="btn">Xác nhận Đặt lịch hẹn</button>
        </form>

        {bookedResult && (
          <div className="flash ok" style={{ marginTop: 12 }}>
            <div>
              <strong>Đặt lịch thành công!</strong> Mã hẹn: <span className="mono">{bookedResult.code}</span> · Thời gian: {fmtDT(bookedResult.preferredAt)}
            </div>
          </div>
        )}
      </div>

      <div className="card portal-lookup-card">
        <div className="card-header">
          <div>
            <h3 className="card-title">Tra cứu Trạng thái Lịch hẹn</h3>
            <div className="muted">Bảo mật theo NĐ 13/2023: nhập mã hẹn + 4 số cuối SĐT</div>
          </div>
        </div>
        <form onSubmit={doLookup} className="filter-bar portal-lookup-form">
          <div className="f-item">
            <label htmlFor="portal-lookup-code">Mã lịch hẹn *</label>
            <input id="portal-lookup-code" required autoComplete="off" value={lookupCode} onChange={(e) => setLookupCode(e.target.value)} placeholder="Nhập mã lịch hẹn" />
          </div>
          <div className="f-item">
            <label htmlFor="portal-lookup-phone">4 số cuối SĐT *</label>
            <input id="portal-lookup-phone" required inputMode="numeric" pattern="[0-9]{4}" maxLength={4} autoComplete="off" value={phoneLast4} onChange={(e) => setPhoneLast4(e.target.value)} placeholder="4 chữ số" />
          </div>
          <button type="submit" className="btn sm portal-lookup-submit" disabled={!lookupIntent || lookupState === 'loading'}>Tra cứu</button>
        </form>

        {lookupState === 'loading' && <div className="portal-lookup-state" role="status">Đang xác minh lịch hẹn…</div>}
        {lookupState === 'invalid' && <div className="portal-lookup-state" role="alert">Nhập mã lịch hẹn và đúng 4 số cuối điện thoại.</div>}
        {lookupState === 'unverified' && <div className="portal-lookup-state" role="alert">{PUBLIC_LOOKUP_DENIED}</div>}

        {lookupResult && lookupState === 'ready' && lookupResult.verified === true && (
          <div className="portal-lookup-result" style={{ display: 'flex', flexDirection: 'column', gap: 10 }}>
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
              <strong className="mono" style={{ fontSize: 16 }}>{lookupResult.code}</strong>
              <StatusBadge status={lookupResult.status} />
            </div>
            <StatePipeline status={lookupResult.status} />
            <div className="form-grid" style={{ background: '#f8fafc', padding: 12, borderRadius: 10, border: '1px solid var(--border)' }}>
              <div><div className="muted">Khách hàng</div><strong>{lookupResult.customerName} ({lookupResult.phoneMasked})</strong></div>
              <div><div className="muted">Biển số</div><strong className="mono">{lookupResult.plate || '—'}</strong></div>
              <div><div className="muted">Dịch vụ</div><strong>{lookupResult.serviceType}</strong></div>
              <div><div className="muted">Giờ hẹn</div><strong>{fmtDT(lookupResult.preferredAt)}</strong></div>
              <div><div className="muted">Khoang / KTV</div><strong>{lookupResult.bayCode || 'Đang điều phối'} / {lookupResult.engineer || '—'}</strong></div>
              <div><div className="muted">Số RO</div><strong className="mono">{lookupResult.roNo || 'Chưa tiếp nhận'}</strong></div>
            </div>
          </div>
        )}
      </div>
    </div>
  );
}
