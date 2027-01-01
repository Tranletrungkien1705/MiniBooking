import React, { useEffect, useRef, useState } from 'react';
import { api, fmtDT, fmtMoney, getApiKey } from '../api';
import { Modal, StatePipeline, StatusBadge } from '../components/UiKit';
import { PUBLIC_LOOKUP_DENIED, publicLookupIntent, acceptsPublicLookup, createPublicLookupOwner } from './portalLookupIntent.mjs';
import './portal-lookup.css';
import { localPortalDate, portalSelection, portalHourAvailable, portalDraft, createPortalOwner, portalUnresolved, clearPortalUnresolved } from './portalBookingIntent.mjs';
import { v2Catalog, v2Query, v2Availability, acceptPreview, acceptSubmitted, exactAvailabilityDenied, portalV2Request, tryMarkPortalUnresolved } from './portalBookingV2.mjs';
import './portal-booking.css';
const storage = () => { try { return window.sessionStorage; } catch { return undefined; } };
const currentKey = () => { try { return getApiKey(); } catch { return null; } };

export default function PortalPage({ onToast }) {
  const [catalog, setCatalog] = useState({ dealers: [], services: [], state: 'loading' });
  const [catalogAttempt, setCatalogAttempt] = useState(0);
  const [schedule, setSchedule] = useState(null);
  const [revision, setRevision] = useState(0);
  const [date, setDate] = useState('');
  const [selectedHour, setSelectedHour] = useState('');
  const [form, setForm] = useState({ customerName: '', phone: '', plate: '', vin: '', dealerCode: '', serviceCode: '', note: '', consentAccepted: false });
  const [bookedResult, setBookedResult] = useState(null);
  const [confirmation, setConfirmation] = useState(null);
  const [sending, setSending] = useState(false);
  const [previewing, setPreviewing] = useState(false);
  const [storageBlocked, setStorageBlocked] = useState(false);
  const [reconciling, setReconciling] = useState(false);
  const [bookingMessage, setBookingMessage] = useState('');
  const [uncertain, setUncertain] = useState(() => portalUnresolved(storage()));
  const [visible, setVisible] = useState(() => document.visibilityState !== 'hidden');
  const catalogOwner = useRef(createPortalOwner());
  const availabilityOwner = useRef(createPortalOwner());
  const catalogKey = useRef(null), scheduleKey = useRef(null);
  const previewOwner = useRef(createPortalOwner()), identityEpoch = useRef(0);
  const cardRef = useRef(null), pendingRef = useRef(null); // in-memory only; never DOM or storage
  const currentAttempt = a => mounted.current && visible && a && pendingRef.current===a &&
    a.identity===identityEpoch.current && a.key===currentKey();
  const sendingRef = useRef(false), mounted = useRef(true);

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

  const invalidateAvailability = () => {
    availabilityOwner.current.invalidate(); previewOwner.current.invalidate(); scheduleKey.current = null; cardRef.current = null;
    setSelectedHour(''); setSchedule(null); setConfirmation(null); setRevision(n => n + 1);
  };
  const reloadCatalog = () => {
    identityEpoch.current+=1; pendingRef.current=null; cardRef.current=null; setBookedResult(null);
    if(portalUnresolved(storage()))setUncertain(true);
    catalogOwner.current.invalidate(); catalogKey.current = null; invalidateAvailability();
    setForm(f => ({ ...f, dealerCode: '', serviceCode: '' }));
    setCatalog({ dealers: [], services: [], state: 'loading' }); setCatalogAttempt(n => n + 1);
  };
  useEffect(() => {
    mounted.current = true;
    const scopeChanged = e => { if (e.key === 'minibooking_apikey' || e.key === null) reloadCatalog(); };
    const onFocus = () => {
      const k=currentKey();
      if(catalogKey.current!==null&&catalogKey.current!==k || cardRef.current&&cardRef.current.key!==k ||
         pendingRef.current&&pendingRef.current.key!==k)reloadCatalog();
    };
    const onVisibility = () => {
      setVisible(document.visibilityState !== 'hidden'); invalidateAvailability();
      if (document.visibilityState !== 'hidden') onFocus();
    };
    const onHide = () => {
      identityEpoch.current+=1;pendingRef.current=null;cardRef.current=null;previewOwner.current.invalidate();
      availabilityOwner.current.invalidate();setConfirmation(null);setBookedResult(null);
      if(portalUnresolved(storage()))setUncertain(true);
    };
    window.addEventListener('storage', scopeChanged); window.addEventListener('focus', onFocus);
    window.addEventListener('pagehide', onHide); document.addEventListener('visibilitychange', onVisibility);
    return () => { mounted.current=false;identityEpoch.current+=1;pendingRef.current=null;cardRef.current=null;
       previewOwner.current.invalidate();catalogOwner.current.invalidate();availabilityOwner.current.invalidate();
      window.removeEventListener('storage', scopeChanged); window.removeEventListener('focus', onFocus);
      window.removeEventListener('pagehide', onHide); document.removeEventListener('visibilitychange', onVisibility); };
  }, []);

  useEffect(() => {
    const owner = catalogOwner.current, ticket = owner.begin(), key = currentKey();
    setCatalog({ dealers: [], services: [], state: 'loading' });
    if (key === null) { setCatalog({ dealers: [], services: [], state: 'error' }); return; }
    api('/api/v1/public/catalog?portalAvailability=true&portalProtocol=receipt-v2', { public: true, cache: 'no-store', noReplay: true }).then(raw => {
      if (!owner.isCurrent(ticket) || key !== currentKey()) return;
      const c = v2Catalog(raw); if (!c) throw new Error('Invalid catalog');
      catalogKey.current = key; setCatalog({ ...c, state: 'ready' });
    }).catch(() => { if (owner.isCurrent(ticket)) setCatalog({ dealers: [], services: [], state: 'error' }); });
    return () => owner.invalidate();
  }, [catalogAttempt]);

  const selection = catalog.state === 'ready' && catalogKey.current === currentKey() ? portalSelection(catalog, date, form.dealerCode, form.serviceCode) : null;
  const query = selection ? v2Query(selection) : '';
  const scope = query + '#' + revision;
  useEffect(() => {
    const owner = availabilityOwner.current, ticket = owner.begin(), key = currentKey();
    if (!query || !visible || key === null || sendingRef.current || uncertain) return;
    api('/api/slots?' + query, { public: true, cache: 'no-store', noReplay: true }).then(raw => {
      if (!owner.isCurrent(ticket) || key !== currentKey() || key !== catalogKey.current) return;
      const availability = v2Availability(selection, raw); if (!availability) throw new Error('Invalid availability');
      scheduleKey.current = key; setSchedule({ scope, availability });
    }).catch(() => { if (owner.isCurrent(ticket)) { scheduleKey.current = key; setSchedule({ scope, error: true }); } });
    return () => owner.invalidate();
  }, [scope, visible, uncertain, previewing, sending, reconciling]);

  const latest = selection && visible && schedule?.scope === scope && scheduleKey.current === currentKey() ? schedule : null;
  const hours = latest?.availability?.hours || [];
  const openCount = hours.filter(h => portalHourAvailable(latest?.availability, h.hour, selection)).length;
  // Only the expressly versioned readiness response from the live current catalog AND
  // current slot scope can enable preview. A legacy/unsupported response stays HOLD.
  const bookingEnabled = catalog.bookingEnabled===true && latest?.availability?.bookingEnabled===true;
  const busy=sending||previewing||reconciling;
  const canSubmit=bookingEnabled&&!busy&&!uncertain&&!storageBlocked&&!confirmation&&Boolean(portalDraft(form,selection,selectedHour,latest?.availability));
  const message = catalog.state === 'loading' ? 'Đang tải danh mục xưởng và dịch vụ…'
    : catalog.state === 'error' ? 'Chưa tải được danh mục. Hãy thử lại.'
    : !catalog.dealers.length || !catalog.services.length ? 'Chưa có xưởng hoặc dịch vụ đang nhận yêu cầu trực tuyến.'
    : !selection ? 'Chọn xưởng, dịch vụ và ngày để kiểm tra lịch.'
    : !latest ? 'Đang kiểm tra lịch xưởng…'
    : latest.error ? 'Chưa tải được lịch. Hãy thử lại, thông tin đã nhập được giữ nguyên.'
    : latest.availability.state === 'unavailable' ? 'Chưa xác minh được lịch nhận dịch vụ tại xưởng đã chọn.'
    : latest.availability.capacity === 0 ? 'Chưa có khoang phù hợp đang sẵn sàng cho dịch vụ này.'
    : openCount === 0 ? 'Không còn khung giờ có khả năng tiếp nhận theo lịch hiện tại.'
    : openCount + ' khung giờ có khả năng tiếp nhận dự kiến. Xưởng vẫn cần xác nhận yêu cầu.';

  const changeFilter = (key, value) => { invalidateAvailability(); setBookingMessage(''); setForm(f => ({...f,[key]:value})); };
  const discardCard=()=>{previewOwner.current.invalidate();cardRef.current=null;setConfirmation(null);};
  const changeDetail=(key,value)=>{discardCard();setForm(f=>({...f,[key]:value}));};
  const chooseHour=hour=>{discardCard();setSelectedHour(hour);};
  const submitBooking=async e=>{
    e.preventDefault();
    if(sendingRef.current||uncertain||portalUnresolved(storage())||!canSubmit)return;
    const draft=portalDraft(form,selection,selectedHour,latest?.availability);
    const key=currentKey(),identity=identityEpoch.current;
    if(!draft||key===null||scheduleKey.current!==key||catalogKey.current!==key)return;
    const owner=previewOwner.current,ticket=owner.begin(),started=performance.now();
    sendingRef.current=true;setPreviewing(true);setBookedResult(null);setBookingMessage('');
    try {
      const raw=await portalV2Request('preview',key,draft.body);
      const prepared=await acceptPreview(raw,started);
      if(!mounted.current||!owner.isCurrent(ticket)||identity!==identityEpoch.current||key!==currentKey()||
         key!==catalogKey.current||!visible)return;
      if(!prepared){setBookingMessage('Chưa xác minh được yêu cầu. Kiểm tra lại trước khi xác nhận.');return;}
      cardRef.current=Object.freeze({draft,key,identity,scope,...prepared});
      setConfirmation(draft);
    } catch {
      if(mounted.current&&owner.isCurrent(ticket))setBookingMessage('Chưa chuẩn bị được yêu cầu. Vui lòng kiểm tra lại.');
    } finally {
      sendingRef.current=false;if(mounted.current)setPreviewing(false);
    }
  };
  const closeConfirmation=()=>{if(!sendingRef.current)discardCard();};
  const showRecorded=(result,phoneTail='')=>{
    clearPortalUnresolved(storage());pendingRef.current=null;setUncertain(false);
    setBookedResult(result);setLookupCode(result.code);setPhoneLast4(phoneTail);
    setBookingMessage('');invalidateAvailability();
    onToast?.(true,'Đã gửi yêu cầu, đang chờ xưởng xác nhận.');
  };
  const confirmBooking=async()=>{
    const card=cardRef.current;
    if(!card||sendingRef.current||uncertain||storageBlocked||portalUnresolved(storage()))return;
    const {draft,key,identity,proof,tag,deadline}=card;
    if(!bookingEnabled||!visible||card.draft!==confirmation||card.scope!==scope||identity!==identityEpoch.current||
       key!==currentKey()||key!==catalogKey.current||key!==scheduleKey.current||draft.hour!==selectedHour||
       performance.now()>=deadline){
      discardCard();setBookingMessage('Phiên xác nhận đã thay đổi hoặc hết hạn. Kiểm tra và xác nhận lại.');return;
    }
    // Consume the one card synchronously, before network dispatch or React re-render.
    const attempt=Object.freeze({proof,tag,key,identity,expectedAt:draft.body.preferredAt});
    cardRef.current=null;setConfirmation(null);
    if(!tryMarkPortalUnresolved(storage())){
      pendingRef.current=null;setStorageBlocked(true);return; // no POST attempted
    }
    sendingRef.current=true;pendingRef.current=attempt;setSending(true);setUncertain(true);
    try {
      const raw=await portalV2Request('submit',key,{...draft.body,portalScopeReceipt:proof});
      if(!currentAttempt(attempt)||document.visibilityState==='hidden')return;
      const result=acceptSubmitted(raw,tag,attempt.expectedAt);
      if(result){showRecorded(result,draft.body.phone.slice(-4));return;}
      // Only this exact verified native availability denial means no submission was made.
      if(exactAvailabilityDenied(raw,tag)){
        clearPortalUnresolved(storage());pendingRef.current=null;setUncertain(false);
        invalidateAvailability();setBookingMessage('Xưởng chưa thể nhận khung giờ đã chọn. Hãy chọn lại.');return;
      }
      setBookingMessage('Chưa xác nhận được kết quả gửi. Không gửi lại.');
    } catch {
      if(mounted.current)setBookingMessage('Chưa xác nhận được kết quả gửi. Không gửi lại.');
    } finally {
      sendingRef.current=false;
      if(mounted.current){
        setSending(false);
        if(portalUnresolved(storage()))setUncertain(true);
      }
    }
  };
  const reconcileBooking=async()=>{
    const attempt=pendingRef.current;
    if(sendingRef.current||!uncertain||!portalUnresolved(storage())||!currentAttempt(attempt)||
       document.visibilityState==='hidden')return;
    sendingRef.current=true;setReconciling(true);
    try{
      // Read-only lookup by exact opaque proof. NEVER replay the submit POST or create a new draft.
      const raw=await portalV2Request('reconcile',attempt.key,{receipt:attempt.proof});
      if(!currentAttempt(attempt)||document.visibilityState==='hidden')return;
      const result=acceptSubmitted(raw,attempt.tag,attempt.expectedAt);
      if(result){showRecorded(result);return;}
      setBookingMessage('Chưa xác minh được yêu cầu. Liên hệ xưởng; không gửi lại.');
    }catch{
      if(mounted.current)setBookingMessage('Chưa xác minh được yêu cầu. Liên hệ xưởng; không gửi lại.');
    }finally{
      sendingRef.current=false;if(mounted.current)setReconciling(false);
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
      <div className="card portal-booking-card">
        <div className="card-header"><div><h3 className="card-title">Đặt lịch dịch vụ</h3><div className="muted">Chọn xưởng và giờ mong muốn. Xưởng sẽ xác nhận sau khi nhận yêu cầu.</div></div></div>
        <form onSubmit={submitBooking} className="portal-booking-form">
          <fieldset className="portal-booking-fields" disabled={busy || uncertain || storageBlocked || Boolean(confirmation)}>
            <div className="form-grid">
              <div><label htmlFor="booking-dealer">Xưởng dịch vụ *</label><select id="booking-dealer" required disabled={catalog.state !== "ready" || !catalog.dealers.length} value={form.dealerCode} onChange={e=>changeFilter("dealerCode",e.target.value)}>
                <option value="">Chọn xưởng</option>{catalog.dealers.map(d=><option key={d.code} value={d.code}>{d.code} · {d.name}</option>)}
              </select></div>
              <div><label htmlFor="booking-service">Gói dịch vụ *</label><select id="booking-service" required disabled={catalog.state !== "ready" || !catalog.services.length} value={form.serviceCode} onChange={e=>changeFilter("serviceCode",e.target.value)}>
                <option value="">Chọn dịch vụ</option>{catalog.services.map(s=><option key={s.serviceCode} value={s.serviceCode}>{s.name}{Number.isFinite(s.stdDurationMinutes) && s.stdDurationMinutes > 0 ? " · "+s.stdDurationMinutes+" phút" : ""}{Number.isFinite(s.estimatedTotalCost) && s.estimatedTotalCost>=0 ? " · "+fmtMoney(s.estimatedTotalCost) : ""}</option>)}
              </select></div>
              <div><label htmlFor="booking-date">Ngày hẹn mong muốn *</label><input id="booking-date" type="date" required min={localPortalDate()} value={date} onChange={e=>{invalidateAvailability();setDate(e.target.value);setBookingMessage("");}} /></div>
              <div><label htmlFor="booking-hour">Khung giờ đã chọn</label><input id="booking-hour" readOnly value={selectedHour} placeholder="Chưa chọn giờ" /></div>
            </div>
            <fieldset className="portal-booking-slots" aria-describedby="booking-slots-status">
              <legend>Khung giờ tại xưởng</legend><p id="booking-slots-status" role="status">{message}</p>
              {catalog.state==="error" && <button type="button" className="btn sm ghost" onClick={reloadCatalog}>Thử tải danh mục</button>}
              {latest?.error && <button type="button" className="btn sm ghost" onClick={invalidateAvailability}>Thử tải lịch</button>}
              {hours.length>0 && <div className="portal-booking-slot-grid">{hours.map(h=>{const open=portalHourAvailable(latest?.availability,h.hour,selection),active=open&&h.hour===selectedHour;return <button key={h.hour} type="button" className="portal-booking-slot" disabled={!open} aria-pressed={active} onClick={()=>chooseHour(h.hour)}><strong>{h.hour}</strong><span>{active?"Đã chọn":open?"Dự kiến "+h.available+" chỗ":"Chưa thể nhận"}</span></button>})}</div>}
            </fieldset>
            {bookingEnabled && <><div className="form-grid">
              <div><label htmlFor="booking-name">Họ tên khách hàng *</label><input id="booking-name" required autoComplete="name" value={form.customerName} onChange={e=>changeDetail("customerName",e.target.value)}/></div>
              <div><label htmlFor="booking-phone">Số điện thoại *</label><input id="booking-phone" required type="tel" autoComplete="tel" value={form.phone} onChange={e=>changeDetail("phone",e.target.value)}/></div>
              <div><label htmlFor="booking-plate">Biển số xe</label><input id="booking-plate" value={form.plate} onChange={e=>changeDetail("plate",e.target.value)}/></div>
              <div><label htmlFor="booking-vin">Số khung (VIN)</label><input id="booking-vin" value={form.vin} onChange={e=>changeDetail("vin",e.target.value)} placeholder="Tùy chọn"/></div>
            </div>
            <div><label htmlFor="booking-note">Yêu cầu cụ thể</label><textarea id="booking-note" rows={2} value={form.note} onChange={e=>changeDetail("note",e.target.value)}/></div>
            <label className="portal-booking-consent"><input type="checkbox" required checked={form.consentAccepted} onChange={e=>changeDetail("consentAccepted",e.target.checked)}/><span>Tôi đồng ý cung cấp thông tin để xưởng tiếp nhận và liên hệ về lịch này.</span></label></>}
          </fieldset>
          <button type="submit" className="btn portal-booking-submit" disabled={!canSubmit}>{!bookingEnabled?"Gửi yêu cầu đang tạm giữ":previewing?"Đang chuẩn bị xác nhận…":sending?"Đang gửi…":"Kiểm tra và xác nhận yêu cầu"}</button>
        </form>
        {!bookingEnabled && <p className="portal-booking-message" role="status">Hiện chỉ xem lịch dự kiến. Chưa xác minh được phạm vi gửi yêu cầu; vui lòng liên hệ xưởng để đặt lịch.</p>}
        {(bookingMessage || uncertain || storageBlocked) && <div className="portal-booking-message" role="alert">
          {storageBlocked?"Không thể lưu trạng thái an toàn trên trình duyệt. Yêu cầu chưa được gửi.":uncertain?"Chưa xác nhận được kết quả gửi yêu cầu trước. Không gửi lại; liên hệ xưởng kiểm tra.":bookingMessage}
          {!storageBlocked&&uncertain&&pendingRef.current&&currentAttempt(pendingRef.current)&&
            <button type="button" className="btn ghost" disabled={busy} onClick={reconcileBooking}>{reconciling?"Đang kiểm tra…":"Kiểm tra kết quả đã gửi"}</button>}
        </div>}
        {bookedResult && <div className="flash ok" role="status"><strong>Đã gửi yêu cầu, đang chờ xưởng xác nhận.</strong> Mã hẹn: <span className="mono">{bookedResult.code}</span> · Thời gian: {fmtDT(bookedResult.preferredAt)}</div>}
        {confirmation && <Modal title="Xác nhận gửi yêu cầu đặt lịch" onClose={closeConfirmation} footer={<>
          <button type="button" className="btn ghost" disabled={sending} onClick={closeConfirmation}>Hủy</button>
          <button type="button" className="btn" disabled={sending} onClick={confirmBooking}>{sending?"Đang gửi…":"Gửi yêu cầu"}</button>
        </>}><div className="portal-booking-confirm">
          <p>Kiểm tra lại thông tin. Xưởng sẽ xác nhận sau khi nhận yêu cầu; đây chưa phải lịch được giữ chỗ.</p>
          <dl><dt>Xưởng</dt><dd>{confirmation.selection.dealerName} ({confirmation.selection.dealer})</dd><dt>Dịch vụ</dt><dd>{confirmation.selection.serviceName} ({confirmation.selection.serviceCode})</dd><dt>Ngày và giờ</dt><dd>{confirmation.selection.date} · {confirmation.hour}</dd><dt>Khách hàng</dt><dd>{confirmation.body.customerName}</dd><dt>Điện thoại</dt><dd>{confirmation.body.phone}</dd>
          {confirmation.body.plate && <><dt>Biển số</dt><dd>{confirmation.body.plate}</dd></>}{confirmation.body.vin && <><dt>VIN</dt><dd>{confirmation.body.vin}</dd></>}{confirmation.body.note && <><dt>Yêu cầu</dt><dd>{confirmation.body.note}</dd></>}</dl>
        </div></Modal>}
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
