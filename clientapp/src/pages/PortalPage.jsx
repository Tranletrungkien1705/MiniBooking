import React, { useEffect, useState } from 'react';
import { api, fmtDT, fmtMoney } from '../api';
import { StatePipeline, StatusBadge } from '../components/UiKit';
import { submitVinaConsent, VinaConsentCheckbox } from '../vinacore-ui';

export default function PortalPage({ onToast }) {
  const [catalog, setCatalog] = useState({ dealers: [], services: [] });
  const [slots, setSlots] = useState([]);
  const [date, setDate] = useState(() => new Date(Date.now() + 86400000).toISOString().slice(0, 10));
  const [selectedHour, setSelectedHour] = useState('09:00');
  const [form, setForm] = useState({
    customerName: '', phone: '', plate: '', vin: '',
    dealerCode: 'VN001', serviceCode: 'BD-10K', serviceType: 'Bảo dưỡng 10.000 km',
    note: '', consentAccepted: false, consentTier2: false
  });
  const [consentAttempted, setConsentAttempted] = useState(false);
  const [bookedResult, setBookedResult] = useState(null);

  const [lookupCode, setLookupCode] = useState('');
  const [phoneLast4, setPhoneLast4] = useState('');
  const [lookupResult, setLookupResult] = useState(null);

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
    setConsentAttempted(true);
    if (!form.consentAccepted) {
      onToast(false, 'Vui lòng đồng ý chính sách xử lý dữ liệu cá nhân Mức 1 theo NĐ 13/2023.');
      return;
    }
    try {
      const preferredAt = `${date}T${selectedHour}:00`;
      const res = await api('/api/book', { method: 'POST', public: true, body: { ...form, preferredAt, channelCode: 'Portal' } });
      submitVinaConsent('', {
        userId: form.phone.trim(),
        email: `${form.phone.trim()}@portal.minibooking.vn`,
        fullName: form.customerName.trim(),
        phone: form.phone.trim(),
        role: 'Customer',
        systemCode: 'MiniBooking',
        consentProfileAndLogin: form.consentAccepted,
        consentPreferencesAndAiHistory: form.consentTier2
      }).catch(() => {});
      setBookedResult(res);
      setLookupCode(res.code);
      setPhoneLast4(form.phone.slice(-4));
      onToast(true, `Đặt lịch thành công! Mã hẹn của bạn: ${res.code}`);
    } catch (err) {
      onToast(false, err.message);
    }
  };

  const doLookup = async (e) => {
    e.preventDefault();
    if (!lookupCode.trim()) return;
    try {
      const qs = phoneLast4 ? `?phoneLast4=${encodeURIComponent(phoneLast4)}` : '';
      const res = await api(`/api/book/${encodeURIComponent(lookupCode.trim())}${qs}`, { public: true });
      setLookupResult(res);
      if (res.verified === false) onToast(false, res.error);
    } catch (err) {
      setLookupResult(null);
      onToast(false, 'Không tìm thấy mã lịch hẹn này.');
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

          <VinaConsentCheckbox
            consentProfileAndLogin={form.consentAccepted}
            consentPreferencesAndAiHistory={form.consentTier2}
            onChangeTier1={(v) => setForm({ ...form, consentAccepted: v })}
            onChangeTier2={(v) => setForm({ ...form, consentTier2: v })}
            showError={consentAttempted}
          />

          <button type="submit" className="btn" disabled={!form.consentAccepted}>Xác nhận Đặt lịch hẹn</button>
        </form>

        {bookedResult && (
          <div className="flash ok" style={{ marginTop: 12 }}>
            <div>
              <strong>Đặt lịch thành công!</strong> Mã hẹn: <span className="mono">{bookedResult.code}</span> · Thời gian: {fmtDT(bookedResult.preferredAt)}
            </div>
          </div>
        )}
      </div>

      <div className="card">
        <div className="card-header">
          <div>
            <h3 className="card-title">Tra cứu Trạng thái Lịch hẹn</h3>
            <div className="muted">Bảo mật theo NĐ 13/2023: nhập mã hẹn + 4 số cuối SĐT</div>
          </div>
        </div>
        <form onSubmit={doLookup} className="filter-bar">
          <div className="f-item">
            <label>Mã lịch hẹn *</label>
            <input required value={lookupCode} onChange={(e) => setLookupCode(e.target.value)} placeholder="VD: AP26030101" />
          </div>
          <div className="f-item">
            <label>4 số cuối SĐT</label>
            <input maxLength={4} value={phoneLast4} onChange={(e) => setPhoneLast4(e.target.value)} placeholder="2233" />
          </div>
          <button type="submit" className="btn sm">Tra cứu</button>
        </form>

        {lookupResult && lookupResult.verified !== false && (
          <div style={{ display: 'flex', flexDirection: 'column', gap: 10 }}>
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
