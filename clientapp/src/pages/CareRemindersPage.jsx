import React, { useEffect, useState } from 'react';
import { api, exportTable, fmtDate, fmtDT } from '../api';
import { Icon, Modal, PaginationBar, StatusBadge } from '../components/UiKit';
import { useVinaPageExport } from '../vinacore-ui';

export default function CareRemindersPage({ onToast, refreshKey }) {
  const [stats, setStats] = useState(null);
  const [data, setData] = useState({ items: [], total: 0, page: 1, pageSize: 25, totalPages: 1 });
  const [filters, setFilters] = useState({ status: '', careType: '', q: '' });
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(25);

  const [showAdd, setShowAdd] = useState(false);
  const [contactModal, setContactModal] = useState(null);
  const [convertModal, setConvertModal] = useState(null);
  const [closeModal, setCloseModal] = useState(null);
  const [logsModal, setLogsModal] = useState(null);

  const [services, setServices] = useState([]);
  const [bays, setBays] = useState([]);
  const [engineers, setEngineers] = useState([]);
  const [reasons, setReasons] = useState([]);

  const [addForm, setAddForm] = useState({
    customerName: '', phone: '', plate: '', vin: '', careType: 'Maintenance',
    dueDate: new Date().toISOString().slice(0, 10), intervalKm: 10000, note: ''
  });
  const [contactForm, setContactForm] = useState({ channel: 'Call', outcome: 'Nghe máy - Hẹn ngày', promisedDate: '', note: '' });
  const [convertForm, setConvertForm] = useState({
    preferredAt: new Date(Date.now() + 86400000).toISOString().slice(0, 16),
    dealerCode: 'VN001', serviceCode: 'BD-10K', serviceType: 'Bảo dưỡng 10.000 km', bayCode: '', engineer: ''
  });
  const [closeForm, setCloseForm] = useState({ reasonCode: 'CARE-OTHER-GARAGE', note: '' });

  const load = async () => {
    try {
      const qs = new URLSearchParams({
        page: String(page), pageSize: String(pageSize),
        ...(filters.status ? { status: filters.status } : {}),
        ...(filters.careType ? { careType: filters.careType } : {}),
        ...(filters.q ? { q: filters.q } : {})
      });
      const [st, list, svcs, bs, engs, rcs] = await Promise.all([
        api('/api/care-stats'),
        api(`/api/care?${qs}`),
        api('/api/v1/masters/service-catalogs?pageSize=50'),
        api('/api/bays?pageSize=50'),
        api('/api/engineers?pageSize=50'),
        api('/api/v1/masters/reason-codes?category=CareClose&pageSize=50')
      ]);
      setStats(st);
      setData(list);
      setServices(svcs.items || []);
      setBays(bs.items || []);
      setEngineers(engs.items || []);
      setReasons(rcs.items || []);
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') onToast(false, e.message);
    }
  };

  useEffect(() => { load(); }, [page, pageSize, filters.status, filters.careType, refreshKey]);

  const submitAdd = async (e) => {
    e.preventDefault();
    try {
      await api('/api/care', { method: 'POST', body: { ...addForm, intervalKm: Number(addForm.intervalKm || 0) || null } });
      onToast(true, 'Đã thêm lịch nhắc CSKH mới');
      setShowAdd(false);
      load();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast(false, err.message);
    }
  };

  const submitContact = async (e) => {
    e.preventDefault();
    try {
      await api(`/api/care/${contactModal.id}/contact`, {
        method: 'POST',
        body: {
          channel: contactForm.channel,
          outcome: contactForm.outcome,
          promisedDate: contactForm.promisedDate || null,
          note: contactForm.note
        }
      });
      onToast(true, `Đã ghi nhận tương tác cho ${contactModal.customerName}`);
      setContactModal(null);
      load();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast(false, err.message);
    }
  };

  const openConvert = (r) => {
    const defaultSvc = r.careType === 'Insurance' ? 'DS-BH' : r.careType === 'WarrantyExpiry' ? 'EV-CHECK' : 'BD-10K';
    const found = services.find((s) => s.serviceCode === defaultSvc);
    const tomorrow = new Date(Date.now() + 86400000);
    tomorrow.setHours(9, 0, 0, 0);
    const iso = new Date(tomorrow.getTime() - tomorrow.getTimezoneOffset() * 60000).toISOString().slice(0, 16);
    setConvertForm({
      preferredAt: iso,
      dealerCode: r.dealerCode || 'VN001',
      serviceCode: found?.serviceCode || defaultSvc,
      serviceType: found?.name || r.careType,
      bayCode: '',
      engineer: ''
    });
    setConvertModal(r);
  };

  const submitConvert = async (e) => {
    e.preventDefault();
    try {
      const res = await api(`/api/care/${convertModal.id}/convert`, { method: 'POST', body: convertForm });
      onToast(true, `Đã chuyển thành lịch hẹn ${res.bookingCode}`);
      setConvertModal(null);
      load();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast(false, err.message);
    }
  };

  const submitClose = async (e) => {
    e.preventDefault();
    try {
      await api(`/api/care/${closeModal.id}/close`, { method: 'POST', body: closeForm });
      onToast(true, 'Đã đóng nhắc CSKH');
      setCloseModal(null);
      load();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast(false, err.message);
    }
  };

  const openLogs = async (r) => {
    try {
      const res = await api(`/api/care/${r.id}/logs`);
      setLogsModal({ reminder: r, logs: res.items || [] });
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast(false, err.message);
    }
  };

  useVinaPageExport(
    {
      title: 'Hàng đợi Chăm sóc Sau dịch vụ & Nhắc Bảo dưỡng',
      onExportExcel: () =>
        exportTable(
          'xlsx',
          'Hàng đợi Chăm sóc Sau dịch vụ & Nhắc Bảo dưỡng',
          ['ID', 'Khách hàng', 'SĐT', 'Biển số', 'Loại nhắc', 'Mốc km', 'Đến hạn', 'Lần gọi', 'Trạng thái', 'Mã hẹn', 'Ghi chú'],
          (data.items || []).map((r) => [r.id, r.customerName, r.phone, r.plate || '', r.careType, r.intervalKm || '', fmtDate(r.dueDate), r.attemptCount, r.status, r.bookingCode || '', r.note || '']),
          'minibooking-cham-soc-khach-hang'
        ),
      onExportPdf: () =>
        exportTable(
          'pdf',
          'Hàng đợi Chăm sóc Sau dịch vụ & Nhắc Bảo dưỡng',
          ['ID', 'Khách hàng', 'SĐT', 'Biển số', 'Loại nhắc', 'Mốc km', 'Đến hạn', 'Lần gọi', 'Trạng thái', 'Mã hẹn', 'Ghi chú'],
          (data.items || []).map((r) => [r.id, r.customerName, r.phone, r.plate || '', r.careType, r.intervalKm || '', fmtDate(r.dueDate), r.attemptCount, r.status, r.bookingCode || '', r.note || '']),
          'minibooking-cham-soc-khach-hang'
        )
    },
    [data.items]
  );

  return (
    <div>
      <div className="kpi-grid">
        <div className="kpi"><div className="kpi-top"><span className="kpi-label">Tổng hàng đợi CSKH</span></div><div className="kpi-val">{stats?.total ?? '—'}</div><div className="kpi-sub">Tất cả chiến dịch nhắc</div></div>
        <div className="kpi"><div className="kpi-top"><span className="kpi-label">Chờ liên hệ (Due)</span></div><div className="kpi-val">{stats?.pending ?? 0}</div><div className="kpi-sub" style={{ color: 'var(--err)' }}>Quá hạn: {stats?.overdue ?? 0}</div></div>
        <div className="kpi"><div className="kpi-top"><span className="kpi-label">Đã liên hệ / Hẹn ngày</span></div><div className="kpi-val">{(stats?.contacted || 0) + (stats?.promised || 0)}</div><div className="kpi-sub">Đã gọi/ZNS: {stats?.contacted ?? 0} · Hứa hẹn: {stats?.promised ?? 0}</div></div>
        <div className="kpi"><div className="kpi-top"><span className="kpi-label">Chuyển đổi thành công</span></div><div className="kpi-val">{stats?.booked ?? 0}</div><div className="kpi-sub">Đã đóng: {stats?.closed ?? 0}</div></div>
      </div>

      <div className="card">
        <div className="card-header">
          <div>
            <h3 className="card-title">Hàng đợi Chăm sóc Sau dịch vụ &amp; Nhắc Bảo dưỡng Định kỳ (5k / 10k / 20k / 40k km)</h3>
            <div className="muted">Tự động sinh khi lệnh sửa chữa hoàn tất · Ghi nhận cuộc gọi, hẹn ngày, chuyển đổi thành lịch hẹn thực</div>
          </div>
          <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
            <button type="button" className="btn sm" onClick={() => setShowAdd(true)}>
              <Icon name="plus" size={14} /> Tạo nhắc CSKH
            </button>
          </div>
        </div>

        <div className="filter-bar">
          <div className="f-item" style={{ flex: 2 }}>
            <label>Tìm kiếm (Tên, SĐT, Biển số)</label>
            <input value={filters.q} onChange={(e) => setFilters({ ...filters, q: e.target.value })} onKeyDown={(e) => { if (e.key === 'Enter') { setPage(1); load(); } }} placeholder="Nhập SĐT hoặc biển số..." />
          </div>
          <div className="f-item">
            <label>Trạng thái</label>
            <select value={filters.status} onChange={(e) => { setPage(1); setFilters({ ...filters, status: e.target.value }); }}>
              <option value="">Tất cả</option>
              <option value="Pending">Chờ liên hệ</option>
              <option value="Scheduled">Đã lên lịch (tương lai)</option>
              <option value="Contacted">Đã liên hệ</option>
              <option value="Promised">Đã hứa hẹn ngày</option>
              <option value="Booked">Đã chuyển lịch hẹn</option>
              <option value="Closed">Đã đóng</option>
            </select>
          </div>
          <div className="f-item">
            <label>Loại nhắc</label>
            <select value={filters.careType} onChange={(e) => { setPage(1); setFilters({ ...filters, careType: e.target.value }); }}>
              <option value="">Tất cả loại</option>
              <option value="Maintenance">Bảo dưỡng định kỳ (5k/10k/20k)</option>
              <option value="CSAT72h">Khảo sát hài lòng CSAT 72h</option>
              <option value="Insurance">Tái tục Bảo hiểm</option>
              <option value="WarrantyExpiry">Sắp hết Bảo hành</option>
            </select>
          </div>
          <button type="button" className="btn sm" onClick={() => { setPage(1); load(); }}>Lọc</button>
        </div>

        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Khách hàng / SĐT</th>
                <th>Biển số / VIN</th>
                <th>Loại nhắc / Mốc km</th>
                <th>Ngày đến hạn</th>
                <th>Tương tác</th>
                <th>Trạng thái</th>
                <th>Mã hẹn</th>
                <th>Ghi chú</th>
                <th>Thao tác</th>
              </tr>
            </thead>
            <tbody>
              {data.items.length === 0 && <tr><td colSpan={9} className="muted">Không có lịch nhắc CSKH nào.</td></tr>}
              {data.items.map((r) => (
                <tr key={r.id}>
                  <td><div><strong>{r.customerName}</strong></div><div className="muted mono">{r.phone}</div></td>
                  <td><div className="mono">{r.plate || '—'}</div><div className="muted mono" style={{ fontSize: 11 }}>{r.vin || ''}</div></td>
                  <td>
                    <div><strong>{r.careType}</strong></div>
                    <div className="muted">{r.ruleCode || '—'} {r.intervalKm ? `· ${r.intervalKm.toLocaleString('vi-VN')} km` : ''}</div>
                  </td>
                  <td className="tnum">{fmtDate(r.dueDate)}</td>
                  <td>
                    <div className="tnum">{r.attemptCount || 0} lần ({r.lastChannel || '—'})</div>
                    <div className="muted" style={{ fontSize: 11 }}>{r.contactedAt ? fmtDT(r.contactedAt) : 'Chưa gọi'}</div>
                  </td>
                  <td><StatusBadge status={r.status} /></td>
                  <td className="mono">{r.bookingCode || '—'}</td>
                  <td style={{ maxWidth: 220 }}>{r.note || '—'}</td>
                  <td>
                    <div style={{ display: 'flex', flexWrap: 'wrap', gap: 4 }}>
                      {r.status !== 'Booked' && r.status !== 'Closed' && (
                        <>
                          <button type="button" className="btn xs info" onClick={() => { setContactForm({ channel: 'Call', outcome: 'Nghe máy - Hẹn ngày', promisedDate: '', note: '' }); setContactModal(r); }}>Ghi nhận gọi</button>
                          <button type="button" className="btn xs success" onClick={() => openConvert(r)}>Đặt lịch hẹn</button>
                          <button type="button" className="btn xs danger" onClick={() => setCloseModal(r)}>Đóng</button>
                        </>
                      )}
                      <button type="button" className="btn xs ghost" onClick={() => openLogs(r)}>Nhật ký</button>
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
          <PaginationBar
            page={data.page}
            pageSize={data.pageSize}
            total={data.total}
            totalPages={data.totalPages}
            onPageChange={setPage}
            onPageSizeChange={(ps) => { setPageSize(ps); setPage(1); }}
          />
        </div>
      </div>

      {showAdd && (
        <Modal title="Tạo nhắc Chăm sóc & Bảo dưỡng mới" onClose={() => setShowAdd(false)} footer={<><button type="button" className="btn ghost" onClick={() => setShowAdd(false)}>Đóng</button><button type="submit" form="addCareForm" className="btn">Lưu nhắc</button></>}>
          <form id="addCareForm" onSubmit={submitAdd} className="form-grid">
            <div><label>Khách hàng *</label><input required value={addForm.customerName} onChange={(e) => setAddForm({ ...addForm, customerName: e.target.value })} /></div>
            <div><label>Số điện thoại *</label><input required value={addForm.phone} onChange={(e) => setAddForm({ ...addForm, phone: e.target.value })} /></div>
            <div><label>Biển số</label><input value={addForm.plate} onChange={(e) => setAddForm({ ...addForm, plate: e.target.value })} /></div>
            <div>
              <label>Loại nhắc</label>
              <select value={addForm.careType} onChange={(e) => setAddForm({ ...addForm, careType: e.target.value })}>
                <option value="Maintenance">Bảo dưỡng định kỳ</option>
                <option value="CSAT72h">Khảo sát hài lòng CSAT 72h</option>
                <option value="Insurance">Tái tục Bảo hiểm</option>
                <option value="WarrantyExpiry">Hết hạn Bảo hành</option>
              </select>
            </div>
            <div><label>Ngày đến hạn *</label><input type="date" required value={addForm.dueDate} onChange={(e) => setAddForm({ ...addForm, dueDate: e.target.value })} /></div>
            <div><label>Mốc bảo dưỡng (km)</label><input type="number" step="5000" value={addForm.intervalKm} onChange={(e) => setAddForm({ ...addForm, intervalKm: e.target.value })} /></div>
            <div style={{ gridColumn: '1 / -1' }}><label>Ghi chú</label><input value={addForm.note} onChange={(e) => setAddForm({ ...addForm, note: e.target.value })} /></div>
          </form>
        </Modal>
      )}

      {contactModal && (
        <Modal title={`Ghi nhận liên hệ CSKH · ${contactModal.customerName}`} onClose={() => setContactModal(null)} footer={<><button type="button" className="btn ghost" onClick={() => setContactModal(null)}>Đóng</button><button type="submit" form="contactCareForm" className="btn info">Lưu tương tác</button></>}>
          <form id="contactCareForm" onSubmit={submitContact} className="form-grid">
            <div>
              <label>Kênh liên hệ</label>
              <select value={contactForm.channel} onChange={(e) => setContactForm({ ...contactForm, channel: e.target.value })}>
                <option value="Call">Gọi điện thoại (Call)</option>
                <option value="Zalo">Zalo ZNS</option>
                <option value="SMS">SMS Brandname</option>
              </select>
            </div>
            <div>
              <label>Kết quả</label>
              <select value={contactForm.outcome} onChange={(e) => setContactForm({ ...contactForm, outcome: e.target.value })}>
                <option value="Nghe máy - Hẹn ngày">Nghe máy - Hẹn ngày</option>
                <option value="Không nghe máy">Không nghe máy</option>
                <option value="Thuê bao / Bận">Thuê bao / Bận</option>
                <option value="Đã gửi tin ZNS">Đã gửi tin ZNS</option>
              </select>
            </div>
            <div><label>Ngày khách hứa vào xưởng (nếu có)</label><input type="date" value={contactForm.promisedDate} onChange={(e) => setContactForm({ ...contactForm, promisedDate: e.target.value })} /></div>
            <div style={{ gridColumn: '1 / -1' }}><label>Nội dung trao đổi</label><textarea rows={2} value={contactForm.note} onChange={(e) => setContactForm({ ...contactForm, note: e.target.value })} /></div>
          </form>
        </Modal>
      )}

      {convertModal && (
        <Modal title={`Chuyển thành Lịch hẹn thực · ${convertModal.customerName}`} wide onClose={() => setConvertModal(null)} footer={<><button type="button" className="btn ghost" onClick={() => setConvertModal(null)}>Hủy</button><button type="submit" form="convertCareForm" className="btn success">Tạo Lịch hẹn</button></>}>
          <form id="convertCareForm" onSubmit={submitConvert} className="form-grid">
            <div>
              <label>Chi nhánh</label>
              <select value={convertForm.dealerCode} onChange={(e) => setConvertForm({ ...convertForm, dealerCode: e.target.value })}>
                <option value="VN001">VN001 - Cầu Giấy</option>
                <option value="VN002">VN002 - Long Biên</option>
                <option value="VN003">VN003 - Quận 7</option>
              </select>
            </div>
            <div>
              <label>Gói dịch vụ thực tế *</label>
              <select value={convertForm.serviceCode} onChange={(e) => {
                const s = services.find((x) => x.serviceCode === e.target.value);
                setConvertForm({ ...convertForm, serviceCode: e.target.value, serviceType: s ? s.name : convertForm.serviceType });
              }}>
                {services.length === 0 && (
                  <option value={convertForm.serviceCode || 'BD-10K'}>
                    {convertForm.serviceCode || 'BD-10K'} — {convertForm.serviceType || 'Bảo dưỡng định kỳ'}
                  </option>
                )}
                {services.map((s) => <option key={s.serviceCode} value={s.serviceCode}>{s.serviceCode} — {s.name}</option>)}
              </select>
            </div>
            <div><label>Thời gian hẹn *</label><input type="datetime-local" required value={convertForm.preferredAt} onChange={(e) => setConvertForm({ ...convertForm, preferredAt: e.target.value })} /></div>
            <div>
              <label>Khoang dự kiến (tùy chọn)</label>
              <select value={convertForm.bayCode} onChange={(e) => setConvertForm({ ...convertForm, bayCode: e.target.value })}>
                <option value="">-- Chưa giữ khoang cụ thể --</option>
                {bays.filter((b) => b.active).map((b) => <option key={b.code} value={b.code}>{b.code} — {b.name}</option>)}
              </select>
            </div>
            <div>
              <label>Kỹ thuật viên (tùy chọn)</label>
              <select value={convertForm.engineer} onChange={(e) => setConvertForm({ ...convertForm, engineer: e.target.value })}>
                <option value="">-- Chưa gán KTV --</option>
                {engineers.filter((x) => x.active).map((x) => <option key={x.code} value={x.name}>{x.code} — {x.name}</option>)}
              </select>
            </div>
          </form>
        </Modal>
      )}

      {closeModal && (
        <Modal title={`Đóng hồ sơ nhắc · ${closeModal.customerName}`} onClose={() => setCloseModal(null)} footer={<><button type="button" className="btn ghost" onClick={() => setCloseModal(null)}>Hủy</button><button type="submit" form="closeCareForm" className="btn danger">Xác nhận đóng</button></>}>
          <form id="closeCareForm" onSubmit={submitClose} style={{ display: 'flex', flexDirection: 'column', gap: 10 }}>
            <div>
              <label>Lý do đóng *</label>
              <select value={closeForm.reasonCode} onChange={(e) => setCloseForm({ ...closeForm, reasonCode: e.target.value })}>
                {reasons.length === 0 && <option value="CARE-OTHER-GARAGE">Khách đã làm nơi khác</option>}
                {reasons.map((r) => <option key={r.code} value={r.code}>{r.code} — {r.name}</option>)}
              </select>
            </div>
            <div><label>Ghi chú thêm</label><textarea rows={2} value={closeForm.note} onChange={(e) => setCloseForm({ ...closeForm, note: e.target.value })} /></div>
          </form>
        </Modal>
      )}

      {logsModal && (
        <Modal title={`Nhật ký chăm sóc · ${logsModal.reminder.customerName}`} onClose={() => setLogsModal(null)} footer={<button type="button" className="btn gray" onClick={() => setLogsModal(null)}>Đóng</button>}>
          {logsModal.logs.length === 0 ? (
            <div className="muted">Chưa có lượt gọi/nhắn nào được ghi nhận.</div>
          ) : (
            <div style={{ display: 'flex', flexDirection: 'column', gap: 8 }}>
              {logsModal.logs.map((l) => (
                <div key={l.id} style={{ padding: 10, borderRadius: 8, border: '1px solid var(--border)' }}>
                  <div style={{ display: 'flex', justifyContent: 'space-between' }}>
                    <strong>{l.channel} · {l.outcome}</strong>
                    <span className="muted">{fmtDT(l.createdAt)}</span>
                  </div>
                  <div className="muted">{l.contactedBy}</div>
                  {l.note && <div>{l.note}</div>}
                </div>
              ))}
            </div>
          )}
        </Modal>
      )}
    </div>
  );
}
