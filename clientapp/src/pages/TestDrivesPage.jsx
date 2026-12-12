import React, { useEffect, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { api, exportTable, fmtDT } from '../api';
import { Icon, Modal, PaginationBar } from '../components/UiKit';
import { useVinaPageExport } from '../vinacore-ui';

const TD_STATUS_BADGE = {
  Scheduled: { label: 'Đã đặt', cls: 'info' },
  Confirmed: { label: 'Đã xác nhận', cls: 'primary' },
  InProgress: { label: 'Đang lái thử', cls: 'warning' },
  Completed: { label: 'Hoàn tất', cls: 'success' },
  Cancelled: { label: 'Đã hủy', cls: 'secondary' },
  NoShow: { label: 'No-Show', cls: 'danger' }
};

export default function TestDrivesPage({ onToast, refreshKey }) {
  const navigate = useNavigate();
  const [vehicles, setVehicles] = useState([]);
  const [data, setData] = useState({ items: [], total: 0, page: 1, pageSize: 15, totalPages: 1 });
  const [status, setStatus] = useState('');
  const [q, setQ] = useState('');
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(15);
  const [loading, setLoading] = useState(true);

  const [bookModal, setBookModal] = useState(false);
  const [bookForm, setBookForm] = useState({
    vehicleCode: '', customerName: '', phone: '', driverLicenseNo: '',
    advisorName: 'CVDV Lê Thị Hương', startAt: new Date(Date.now() + 3600000).toISOString().slice(0, 16),
    durationMinutes: 60, note: ''
  });

  const [vehModal, setVehModal] = useState(false);
  const [vehForm, setVehForm] = useState({
    code: '', dealerCode: 'VN001', model: '', specName: '', plate: '', fuelType: 'Xăng', color: 'Trắng', odoKm: 0, status: 'Ready'
  });

  const load = async () => {
    setLoading(true);
    try {
      const qs = new URLSearchParams({
        page: String(page), pageSize: String(pageSize),
        ...(status ? { status } : {}), ...(q ? { q } : {})
      });
      const [vRes, bRes] = await Promise.all([
        api('/api/v1/test-drives/vehicles'),
        api(`/api/v1/test-drives?${qs}`)
      ]);
      const vItems = vRes.items || [];
      setVehicles(vItems);
      setData(bRes);
      if (!bookForm.vehicleCode && vItems.length > 0) {
        setBookForm((p) => ({ ...p, vehicleCode: vItems[0].code }));
      }
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') onToast(false, e.message);
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => { load(); }, [page, pageSize, status, refreshKey]);

  const submitBook = async (e) => {
    e.preventDefault();
    try {
      await api('/api/v1/test-drives', {
        method: 'POST',
        body: { ...bookForm, durationMinutes: Number(bookForm.durationMinutes || 60) }
      });
      onToast(true, 'Đã đặt lịch lái thử thành công');
      setBookModal(false);
      load();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast(false, err.message);
    }
  };

  const submitVeh = async (e) => {
    e.preventDefault();
    try {
      await api('/api/v1/test-drives/vehicles', {
        method: 'POST',
        body: { ...vehForm, odoKm: Number(vehForm.odoKm || 0), active: true }
      });
      onToast(true, 'Đã lưu thông tin xe Demo lái thử');
      setVehModal(false);
      load();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast(false, err.message);
    }
  };

  const act = async (b, action) => {
    if (action === 'complete') {
      navigate(`/test-drives/${encodeURIComponent(b.code)}?tab=handover`, { state: { booking: b } });
      return;
    }
    try {
      await api(`/api/v1/test-drives/${encodeURIComponent(b.code)}/${action}`, { method: 'POST', body: {} });
      onToast(true, `Đã cập nhật lịch lái thử ${b.code} (${action})`);
      load();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast(false, err.message);
    }
  };

  useVinaPageExport(
    {
      title: 'Lịch đặt Lái thử Khách hàng',
      onExportExcel: () =>
        exportTable(
          'xlsx',
          'Lịch đặt Lái thử Khách hàng',
          ['Mã', 'Xe Demo', 'Model', 'Khách hàng', 'SĐT', 'GPLX', 'Bắt đầu', 'Kết thúc', 'ODO đi-về', 'Trạng thái'],
          (data.items || []).map((b) => [b.code, b.vehicleCode, b.model, b.customerName, b.phone, b.driverLicenseNo || '', fmtDT(b.startAt), fmtDT(b.endAt), `${b.startOdoKm || 0}-${b.endOdoKm || ''}`, b.status]),
          'minibooking-lich-lai-thu'
        ),
      onExportPdf: () =>
        exportTable(
          'pdf',
          'Lịch đặt Lái thử Khách hàng',
          ['Mã', 'Xe Demo', 'Model', 'Khách hàng', 'SĐT', 'GPLX', 'Bắt đầu', 'Kết thúc', 'ODO đi-về', 'Trạng thái'],
          (data.items || []).map((b) => [b.code, b.vehicleCode, b.model, b.customerName, b.phone, b.driverLicenseNo || '', fmtDT(b.startAt), fmtDT(b.endAt), `${b.startOdoKm || 0}-${b.endOdoKm || ''}`, b.status]),
          'minibooking-lich-lai-thu'
        )
    },
    [data.items]
  );

  return (
    <div>
      <div className="card">
        <div className="card-header">
          <div>
            <h3 className="card-title">Đội xe Lái thử Demo (Test-Drive Fleet)</h3>
            <div className="muted">Quản lý tình trạng xe Demo, ODO và chặn trùng khung giờ lái thử</div>
          </div>
          <div style={{ display: 'flex', gap: 8 }}>
            <button type="button" className="btn sm ghost" onClick={() => setVehModal(true)}>
              <Icon name="plus" size={14} /> Thêm xe Demo
            </button>
            <button type="button" className="btn sm" onClick={() => setBookModal(true)}>
              <Icon name="plus" size={14} /> Đặt lịch Lái thử
            </button>
          </div>
        </div>
        <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(210px, 1fr))', gap: 10 }}>
          {vehicles.map((v) => (
            <div key={v.code} style={{ border: '1px solid var(--border)', borderRadius: 10, padding: '10px 12px', background: '#f8fafc' }}>
              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 4 }}>
                <strong className="mono">{v.code}</strong>
                <span className={`badge ${v.status === 'Ready' ? 'success' : v.status === 'OnDrive' ? 'warning' : 'danger'}`}>{v.status}</span>
              </div>
              <div style={{ fontWeight: 700, fontSize: 13 }}>{v.model}</div>
              <div className="muted">{v.plate} · {v.fuelType} · {Number(v.odoKm || 0).toLocaleString('vi-VN')} km</div>
            </div>
          ))}
        </div>
      </div>

      <div className="card">
        <div className="card-header">
          <div>
            <h3 className="card-title">Lịch đặt Lái thử Khách hàng (Test-Drive Bookings)</h3>
          </div>
        </div>

        <div className="filter-bar">
          <div className="f-item" style={{ flex: 2 }}>
            <label>Tìm kiếm</label>
            <input value={q} onChange={(e) => setQ(e.target.value)} onKeyDown={(e) => { if (e.key === 'Enter') { setPage(1); load(); } }} placeholder="Mã, khách hàng, SĐT, dòng xe..." />
          </div>
          <div className="f-item">
            <label>Trạng thái</label>
            <select value={status} onChange={(e) => { setPage(1); setStatus(e.target.value); }}>
              <option value="">Tất cả</option>
              <option value="Scheduled">Đã đặt</option>
              <option value="Confirmed">Đã xác nhận</option>
              <option value="InProgress">Đang lái thử</option>
              <option value="Completed">Hoàn tất</option>
              <option value="Cancelled">Đã hủy</option>
            </select>
          </div>
          <button type="button" className="btn sm" onClick={() => { setPage(1); load(); }}>Lọc</button>
        </div>

        <div className="table-wrap" data-no-row-detail="true">
          <table>
            <thead>
              <tr>
                <th>Mã</th>
                <th>Xe Demo / Model</th>
                <th>Khách hàng / SĐT</th>
                <th>GPLX / Tư vấn</th>
                <th>Khung giờ</th>
                <th>ODO / Đánh giá</th>
                <th>Trạng thái</th>
                <th>Thao tác</th>
              </tr>
            </thead>
            <tbody>
              {loading && <tr><td colSpan={8} className="muted">Đang tải lịch lái thử...</td></tr>}
              {!loading && data.items.length === 0 && <tr><td colSpan={8} className="muted">Chưa có lịch lái thử.</td></tr>}
              {data.items.map((b) => {
                const badge = TD_STATUS_BADGE[b.status] || { label: b.status, cls: 'secondary' };
                const openDetail = () => navigate(`/test-drives/${encodeURIComponent(b.code)}`, { state: { booking: b } });
                return (
                  <tr key={b.code} data-no-row-detail="true" onClick={openDetail} style={{ cursor: 'pointer' }}>
                    <td className="mono"><strong>{b.code}</strong><div className="muted">{b.dealerCode}</div></td>
                    <td><strong>{b.vehicleCode}</strong><div className="muted">{b.model}</div></td>
                    <td><strong>{b.customerName}</strong><div className="muted mono">{b.phone}</div></td>
                    <td><div className="mono">{b.driverLicenseNo || 'Kiểm tra tại quầy'}</div><div className="muted">{b.advisorName}</div></td>
                    <td className="tnum">{fmtDT(b.startAt)}<div className="muted">→ {fmtDT(b.endAt)}</div></td>
                    <td className="tnum">{b.startOdoKm || '—'} → {b.endOdoKm || '—'} km {b.feedbackRating ? `· ★${b.feedbackRating}` : ''}</td>
                    <td><span className={`badge ${badge.cls}`}>{badge.label}</span></td>
                    <td onClick={(e) => e.stopPropagation()}>
                      <div style={{ display: 'flex', gap: 4, flexWrap: 'wrap' }}>
                        <button type="button" className="btn xs ghost" onClick={openDetail}>Chi tiết →</button>
                        {b.status === 'Scheduled' && <button type="button" className="btn xs info" onClick={() => act(b, 'confirm')}>Xác nhận</button>}
                        {(b.status === 'Scheduled' || b.status === 'Confirmed') && <button type="button" className="btn xs" onClick={() => act(b, 'start')}>Giao xe</button>}
                        {(b.status === 'Confirmed' || b.status === 'InProgress') && <button type="button" className="btn xs success" onClick={() => act(b, 'complete')}>Trả xe</button>}
                        {(b.status === 'Scheduled' || b.status === 'Confirmed') && <button type="button" className="btn xs danger" onClick={() => act(b, 'cancel')}>Hủy</button>}
                      </div>
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
          <PaginationBar page={data.page} pageSize={data.pageSize} total={data.total} totalPages={data.totalPages} onPageChange={setPage} onPageSizeChange={(ps) => { setPageSize(ps); setPage(1); }} />
        </div>
      </div>

      {bookModal && (
        <Modal title="Đặt lịch Lái thử Xe (Kiểm tra trùng giờ)" onClose={() => setBookModal(false)} footer={<><button type="button" className="btn ghost" onClick={() => setBookModal(false)}>Đóng</button><button type="submit" form="tdBookForm" className="btn">Lưu lịch Lái thử</button></>}>
          <form id="tdBookForm" onSubmit={submitBook} className="form-grid">
            <div><label>Xe Demo *</label><select required value={bookForm.vehicleCode} onChange={(e) => setBookForm({ ...bookForm, vehicleCode: e.target.value })}>{vehicles.map((v) => <option key={v.code} value={v.code}>{v.code} — {v.model} ({v.plate})</option>)}</select></div>
            <div><label>Thời gian bắt đầu *</label><input type="datetime-local" required value={bookForm.startAt} onChange={(e) => setBookForm({ ...bookForm, startAt: e.target.value })} /></div>
            <div><label>Khách hàng *</label><input required value={bookForm.customerName} onChange={(e) => setBookForm({ ...bookForm, customerName: e.target.value })} /></div>
            <div><label>Số điện thoại *</label><input required value={bookForm.phone} onChange={(e) => setBookForm({ ...bookForm, phone: e.target.value })} /></div>
            <div><label>Số GPLX (nếu có)</label><input value={bookForm.driverLicenseNo} onChange={(e) => setBookForm({ ...bookForm, driverLicenseNo: e.target.value })} /></div>
            <div><label>Thời lượng (phút)</label><input type="number" value={bookForm.durationMinutes} onChange={(e) => setBookForm({ ...bookForm, durationMinutes: e.target.value })} /></div>
          </form>
        </Modal>
      )}

      {vehModal && (
        <Modal title="Thêm / Cập nhật Xe Demo Lái thử" onClose={() => setVehModal(false)} footer={<><button type="button" className="btn ghost" onClick={() => setVehModal(false)}>Đóng</button><button type="submit" form="tdVehForm" className="btn">Lưu xe Demo</button></>}>
          <form id="tdVehForm" onSubmit={submitVeh} className="form-grid">
            <div><label>Mã xe Demo *</label><input required value={vehForm.code} onChange={(e) => setVehForm({ ...vehForm, code: e.target.value })} placeholder="TD-SF-06" /></div>
            <div><label>Chi nhánh</label><input value={vehForm.dealerCode} onChange={(e) => setVehForm({ ...vehForm, dealerCode: e.target.value })} /></div>
            <div><label>Dòng xe *</label><input required value={vehForm.model} onChange={(e) => setVehForm({ ...vehForm, model: e.target.value })} /></div>
            <div><label>Biển số *</label><input required value={vehForm.plate} onChange={(e) => setVehForm({ ...vehForm, plate: e.target.value })} /></div>
            <div><label>Nhiên liệu</label><select value={vehForm.fuelType} onChange={(e) => setVehForm({ ...vehForm, fuelType: e.target.value })}><option value="Xăng">Xăng</option><option value="Hybrid">Hybrid</option><option value="EV">EV</option></select></div>
            <div><label>ODO hiện tại (km)</label><input type="number" value={vehForm.odoKm} onChange={(e) => setVehForm({ ...vehForm, odoKm: e.target.value })} /></div>
          </form>
        </Modal>
      )}
    </div>
  );
}