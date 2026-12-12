import React, { useEffect, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { api, exportTable, fmtDT } from '../api';
import { Icon, Modal, PaginationBar } from '../components/UiKit';
import { useVinaPageExport } from '../vinacore-ui';

export default function RecallBookingPage({ onOpenAction, onOpenDetail, onToast, refreshKey }) {
  const navigate = useNavigate();
  const [campaigns, setCampaigns] = useState([]);
  const [data, setData] = useState({ items: [], total: 0, page: 1, pageSize: 15, totalPages: 1 });
  const [roQueue, setRoQueue] = useState([]);
  const [campFilter, setCampFilter] = useState('');
  const [statusFilter, setStatusFilter] = useState('');
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(15);
  const [loading, setLoading] = useState(true);

  const [campModal, setCampModal] = useState(false);
  const [campForm, setCampForm] = useState({ campaignCode: '', title: '', modelScope: 'Santa Fe', severity: 'Safety', estimatedMinutes: 60, partsKitCode: '' });

  const [bookItem, setBookItem] = useState(null);
  const [bookForm, setBookForm] = useState({ preferredAt: new Date(Date.now() + 86400000).toISOString().slice(0, 10) + 'T09:00', dealerCode: 'VN001', bayCode: 'KHOANG-02', engineer: '', note: '' });

  const load = async () => {
    setLoading(true);
    try {
      const qs = new URLSearchParams({ page: String(page), pageSize: String(pageSize), ...(campFilter ? { campaignCode: campFilter } : {}), ...(statusFilter ? { status: statusFilter } : {}) });
      const [cRes, iRes, confRes, chkRes] = await Promise.all([
        api('/api/v1/recall-campaigns'),
        api(`/api/v1/recall-campaigns/items?${qs}`),
        api('/api/appointments?status=Confirmed&page=1&pageSize=25').catch(() => ({ items: [] })),
        api('/api/appointments?status=CheckedIn&page=1&pageSize=25').catch(() => ({ items: [] }))
      ]);
      setCampaigns(cRes.items || []);
      setData(iRes);
      setRoQueue([...(chkRes.items || []), ...(confRes.items || [])]);
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') onToast(false, e.message);
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => { load(); }, [page, pageSize, campFilter, statusFilter, refreshKey]);

  const submitCamp = async (e) => {
    e.preventDefault();
    try {
      await api('/api/v1/recall-campaigns', { method: 'POST', body: { ...campForm, estimatedMinutes: Number(campForm.estimatedMinutes || 60) } });
      onToast(true, 'Đã tạo chiến dịch triệu hồi & khớp danh sách VIN');
      setCampModal(false);
      load();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast(false, err.message);
    }
  };

  const submitBookSlot = async (e) => {
    e.preventDefault();
    if (!bookItem) return;
    try {
      const res = await api(`/api/v1/recall-campaigns/items/${bookItem.id}/book`, { method: 'POST', body: bookForm });
      onToast(true, `Đã đặt lịch hẹn xưởng ${res.appointmentCode} cho VIN ${bookItem.vin}`);
      setBookItem(null);
      load();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast(false, err.message);
    }
  };

  const completeItem = async (id) => {
    try {
      await api(`/api/v1/recall-campaigns/items/${id}/complete`, { method: 'POST', body: {} });
      onToast(true, 'Đã đánh dấu hoàn tất chiến dịch triệu hồi cho xe');
      load();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast(false, err.message);
    }
  };

  useVinaPageExport(
    {
      title: 'Danh sách VIN Chiến dịch Triệu hồi tại Xưởng',
      onExportExcel: () =>
        exportTable(
          'xlsx',
          'Danh sách VIN Chiến dịch Triệu hồi tại Xưởng',
          ['Chiến dịch', 'Số khung VIN', 'Khách hàng', 'SĐT', 'Biển số', 'Mã hẹn xưởng', 'Trạng thái'],
          (data.items || []).map((x) => [x.campaignCode, x.vin, x.customerName, x.phone, x.plate || '', x.appointmentCode || '', x.status]),
          'minibooking-trieu-hoi-xuong'
        ),
      onExportPdf: () =>
        exportTable(
          'pdf',
          'Danh sách VIN Chiến dịch Triệu hồi tại Xưởng',
          ['Chiến dịch', 'Số khung VIN', 'Khách hàng', 'SĐT', 'Biển số', 'Mã hẹn xưởng', 'Trạng thái'],
          (data.items || []).map((x) => [x.campaignCode, x.vin, x.customerName, x.phone, x.plate || '', x.appointmentCode || '', x.status]),
          'minibooking-trieu-hoi-xuong'
        )
    },
    [data.items]
  );

  return (
    <div>
      <div className="card">
        <div className="card-header">
          <div>
            <h3 className="card-title">Chiến dịch Triệu hồi tại Xưởng (Recall Campaign Booking)</h3>
            <div className="muted">Theo dõi tỷ lệ tiếp cận VIN và chuyển đổi thẳng thành Lịch hẹn vào Khoang dịch vụ</div>
          </div>
          <button type="button" className="btn sm" onClick={() => setCampModal(true)}><Icon name="plus" size={14} /> Tạo chiến dịch Triệu hồi</button>
        </div>
        <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(260px, 1fr))', gap: 10 }}>
          {campaigns.map((c) => (
            <div
              key={c.campaignCode}
              onClick={() => navigate(`/recalls/${encodeURIComponent(c.campaignCode)}`, { state: { campaign: c } })}
              style={{ border: '1px solid var(--border)', borderRadius: 10, padding: '10px 14px', background: '#fff', cursor: 'pointer' }}
            >
              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                <strong className="mono">{c.campaignCode}</strong>
                <span className={`badge ${c.severity === 'Safety' ? 'danger' : 'info'}`}>{c.severity}</span>
              </div>
              <div style={{ fontWeight: 700, fontSize: 13, margin: '4px 0' }}>{c.title}</div>
              <div className="muted">{c.modelScope} · {c.estimatedMinutes}p · Kit: {c.partsKitCode || 'N/A'}</div>
              <div style={{ fontSize: 12, marginTop: 6, display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 8 }}>
                <span>
                  Ảnh hưởng: <strong>{c.affectedCount}</strong> · Đã đặt hẹn: <strong>{c.bookedCount}</strong> · Xong: <strong style={{ color: 'var(--ok)' }}>{c.completedCount}</strong>
                </span>
                <span style={{ color: 'var(--brand)', fontWeight: 600 }}>Chi tiết →</span>
              </div>
            </div>
          ))}
        </div>
      </div>

      <div className="card">
        <div className="card-header">
          <h3 className="card-title">Danh sách VIN Thuộc Chiến dịch &amp; Đặt Khoang Xưởng</h3>
        </div>

        <div className="filter-bar">
          <div className="f-item">
            <label>Chiến dịch</label>
            <select value={campFilter} onChange={(e) => { setPage(1); setCampFilter(e.target.value); }}>
              <option value="">Tất cả chiến dịch</option>
              {campaigns.map((c) => <option key={c.campaignCode} value={c.campaignCode}>{c.campaignCode}</option>)}
            </select>
          </div>
          <div className="f-item">
            <label>Trạng thái</label>
            <select value={statusFilter} onChange={(e) => { setPage(1); setStatusFilter(e.target.value); }}>
              <option value="">Tất cả</option>
              <option value="PendingContact">Chờ liên hệ đặt hẹn</option>
              <option value="Booked">Đã tạo lịch xưởng</option>
              <option value="Completed">Đã khắc phục</option>
            </select>
          </div>
          <button type="button" className="btn sm" onClick={() => { setPage(1); load(); }}>Lọc</button>
        </div>

        <div className="table-wrap" data-no-row-detail="true">
          <table>
            <thead>
              <tr><th>Chiến dịch</th><th>Số khung VIN</th><th>Khách hàng / SĐT</th><th>Biển số</th><th>Lịch hẹn Xưởng</th><th>Trạng thái</th><th>Thao tác</th></tr>
            </thead>
            <tbody>
              {loading && <tr><td colSpan={7} className="muted">Đang tải danh sách VIN triệu hồi...</td></tr>}
              {!loading && data.items.length === 0 && <tr><td colSpan={7} className="muted">Không có bản ghi phù hợp.</td></tr>}
              {data.items.map((it) => {
                const openRecallDetail = () => navigate(`/recalls/${encodeURIComponent(it.id)}`, { state: { recallItem: it } });
                return (
                  <tr key={it.id} data-no-row-detail="true" onClick={openRecallDetail} style={{ cursor: 'pointer' }}>
                    <td className="mono"><strong>{it.campaignCode}</strong></td>
                    <td className="mono">{it.vin}</td>
                    <td><strong>{it.customerName}</strong><div className="muted mono">{it.phone}</div></td>
                    <td className="mono">{it.plate || '—'}</td>
                    <td>{it.appointmentCode ? <span className="badge primary mono">{it.appointmentCode}</span> : <span className="muted">Chưa đặt</span>}{it.bookedAt && <div className="muted">{fmtDT(it.bookedAt)}</div>}</td>
                    <td><span className={`badge ${it.status === 'Completed' ? 'success' : it.status === 'Booked' ? 'info' : 'warning'}`}>{it.status}</span></td>
                    <td onClick={(e) => e.stopPropagation()}>
                      <div style={{ display: 'flex', gap: 5, flexWrap: 'wrap' }}>
                        <button type="button" className="btn xs ghost" onClick={openRecallDetail}>Chi tiết →</button>
                        {it.status === 'PendingContact' && <button type="button" className="btn xs" onClick={() => setBookItem(it)}>Đặt lịch Xưởng</button>}
                        {it.status !== 'Completed' && <button type="button" className="btn xs success" onClick={() => completeItem(it.id)}>Hoàn tất</button>}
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

      {campModal && (
        <Modal title="Mở Chiến dịch Triệu hồi mới" onClose={() => setCampModal(false)} footer={<><button type="button" className="btn ghost" onClick={() => setCampModal(false)}>Đóng</button><button type="submit" form="rcForm" className="btn">Lưu chiến dịch</button></>}>
          <form id="rcForm" onSubmit={submitCamp} className="form-grid">
            <div><label>Mã chiến dịch *</label><input required value={campForm.campaignCode} onChange={(e) => setCampForm({ ...campForm, campaignCode: e.target.value })} placeholder="RC-2026-NEW" /></div>
            <div><label>Mức độ</label><select value={campForm.severity} onChange={(e) => setCampForm({ ...campForm, severity: e.target.value })}><option value="Safety">Safety (Khẩn cấp an toàn)</option><option value="ServiceAction">ServiceAction</option></select></div>
            <div style={{ gridColumn: '1 / -1' }}><label>Tiêu đề chiến dịch *</label><input required value={campForm.title} onChange={(e) => setCampForm({ ...campForm, title: e.target.value })} /></div>
            <div><label>Dòng xe áp dụng</label><input value={campForm.modelScope} onChange={(e) => setCampForm({ ...campForm, modelScope: e.target.value })} /></div>
            <div><label>Thời lượng chuẩn (phút)</label><input type="number" value={campForm.estimatedMinutes} onChange={(e) => setCampForm({ ...campForm, estimatedMinutes: e.target.value })} /></div>
          </form>
        </Modal>
      )}

      {bookItem && (
        <Modal title={`Đặt Lịch Xưởng Triệu hồi — ${bookItem.vin}`} onClose={() => setBookItem(null)} footer={<><button type="button" className="btn ghost" onClick={() => setBookItem(null)}>Hủy</button><button type="submit" form="rcBookForm" className="btn">Tạo Lịch hẹn</button></>}>
          <form id="rcBookForm" onSubmit={submitBookSlot} className="form-grid">
            <div><label>Thời gian hẹn *</label><input type="datetime-local" required value={bookForm.preferredAt} onChange={(e) => setBookForm({ ...bookForm, preferredAt: e.target.value })} /></div>
            <div><label>Chi nhánh</label><input value={bookForm.dealerCode} onChange={(e) => setBookForm({ ...bookForm, dealerCode: e.target.value })} /></div>
            <div><label>Khoang dự kiến</label><input value={bookForm.bayCode} onChange={(e) => setBookForm({ ...bookForm, bayCode: e.target.value })} /></div>
            <div><label>Kỹ thuật viên</label><input value={bookForm.engineer} onChange={(e) => setBookForm({ ...bookForm, engineer: e.target.value })} /></div>
          </form>
        </Modal>
      )}

      <div className="card">
        <div className="card-header">
          <div>
            <h3 className="card-title">B6 · Hàng đợi Check-in Đối chiếu Recall &amp; Chuyển mở Lệnh sửa chữa (RO)</h3>
            <div className="muted">Kiểm tra chéo VIN/Biển số xe vào xưởng với chiến dịch triệu hồi trước khi mở RO &amp; gán Khoang/KTV</div>
          </div>
        </div>
        <div className="table-wrap" data-no-row-detail="true">
          <table>
            <thead>
              <tr>
                <th>Mã hẹn</th>
                <th>Khách hàng / Biển số / VIN</th>
                <th>Dịch vụ</th>
                <th>Số RO</th>
                <th>Cảnh báo Recall VIN</th>
                <th>Trạng thái</th>
                <th>Mở RO / Gán Khoang</th>
              </tr>
            </thead>
            <tbody>
              {roQueue.length === 0 && <tr><td colSpan={7} className="muted">Chưa có xe chờ mở RO.</td></tr>}
              {roQueue.map((a) => {
                const matchedRecall = (data.items || []).find((r) => r.status !== 'Completed' && ((a.vin && r.vin === a.vin) || (a.plate && r.plate === a.plate)));
                const openTarget = () =>
                  matchedRecall
                    ? navigate(`/recalls/${encodeURIComponent(matchedRecall.id)}`, { state: { recallItem: matchedRecall } })
                    : onOpenDetail?.(a.code);
                return (
                  <tr key={a.code} data-no-row-detail="true" onClick={openTarget} style={{ cursor: 'pointer' }}>
                    <td className="mono"><strong>{a.code}</strong></td>
                    <td><strong>{a.customerName}</strong><div className="muted mono">{a.plate || '—'} · {a.vin || 'Chưa có VIN'}</div></td>
                    <td>{a.serviceType}</td>
                    <td className="mono"><strong>{a.roNo || 'Chưa cấp RO'}</strong></td>
                    <td>
                      {matchedRecall ? (
                        <span className="badge danger">Dính Recall {matchedRecall.campaignCode}</span>
                      ) : (
                        <span className="badge success">Sạch Recall</span>
                      )}
                    </td>
                    <td><span className="badge info">{a.status}</span></td>
                    <td onClick={(e) => e.stopPropagation()}>
                      <div style={{ display: 'flex', gap: 5, flexWrap: 'wrap' }}>
                        <button type="button" className="btn xs ghost" onClick={openTarget}>Chi tiết →</button>
                        {a.status === 'Confirmed' && onOpenAction && (
                          <button type="button" className="btn xs" onClick={() => onOpenAction(a, 'checkin')}>Check-in &amp; Mở RO</button>
                        )}
                        {a.status === 'CheckedIn' && onOpenAction && (
                          <button type="button" className="btn xs info" onClick={() => onOpenAction(a, 'assign')}>Gán Khoang &amp; KTV</button>
                        )}
                      </div>
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      </div>
    </div>
  );
}