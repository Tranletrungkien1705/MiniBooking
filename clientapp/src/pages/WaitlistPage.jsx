import React, { useEffect, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { api, exportTable, fmtDate, fmtDT } from '../api';
import { Icon, Modal, PaginationBar, StatusBadge } from '../components/UiKit';
import { useVinaPageExport } from '../vinacore-ui';

export default function WaitlistPage({ onOpenAction, onOpenDetail, onToast, refreshKey }) {
  const navigate = useNavigate();
  const [waitlist, setWaitlist] = useState({ items: [], total: 0, page: 1, pageSize: 25, totalPages: 1 });
  const [noShowList, setNoShowList] = useState([]);
  const [lateList, setLateList] = useState([]);
  const [audits, setAudits] = useState({ items: [], total: 0, page: 1, pageSize: 15, totalPages: 1 });
  const [status, setStatus] = useState('');
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(25);
  const [showAdd, setShowAdd] = useState(false);
  const [promoteItem, setPromoteItem] = useState(null);
  const [bays, setBays] = useState([]);
  const [engineers, setEngineers] = useState([]);

  const [newForm, setNewForm] = useState({
    customerName: '', phone: '', plate: '', dealerCode: 'VN001',
    serviceCode: 'BD-10K', serviceType: 'Bảo dưỡng 10.000 km',
    desiredDate: new Date().toISOString().slice(0, 10), desiredTimeRange: '08:00-11:30', priority: 1, note: ''
  });

  const [promoteForm, setPromoteForm] = useState({
    preferredAt: new Date(Date.now() + 3600000).toISOString().slice(0, 16),
    bayCode: 'KHOANG-01', engineer: 'Nguyễn Văn Hùng', advisorName: 'CVDV Lê Thị Hương'
  });

  const load = async () => {
    try {
      const [w, a, b, e, nsRes, reqRes, confRes] = await Promise.all([
        api(`/api/v1/waitlist?page=${page}&pageSize=${pageSize}${status ? `&status=${status}` : ''}`),
        api('/api/v1/audit-logs?page=1&pageSize=15'),
        api('/api/bays?pageSize=50'),
        api('/api/engineers?pageSize=50'),
        api('/api/appointments?status=NoShow&page=1&pageSize=25').catch(() => ({ items: [] })),
        api('/api/appointments?status=Requested&page=1&pageSize=25').catch(() => ({ items: [] })),
        api('/api/appointments?status=Confirmed&page=1&pageSize=25').catch(() => ({ items: [] }))
      ]);
      setWaitlist(w);
      setAudits(a);
      setBays(b.items || []);
      setEngineers(e.items || []);
      setNoShowList(nsRes.items || []);
      const nowMs = Date.now();
      const overdue = [...(reqRes.items || []), ...(confRes.items || [])].filter((x) => new Date(x.preferredAt).getTime() < nowMs);
      setLateList(overdue);
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast(false, err.message);
    }
  };

  const markNoShow = async (code) => {
    try {
      await api(`/api/appointments/${encodeURIComponent(code)}/cancel?noShow=true&reason=${encodeURIComponent('Khách trễ hẹn / Không đến (No-Show)')}`, { method: 'POST', body: {} });
      onToast(true, `Đã chuyển ${code} sang trạng thái No-Show & nhả slot khoang.`);
      load();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast(false, err.message);
    }
  };

  const reopenNoShow = async (code) => {
    try {
      await api(`/api/appointments/${encodeURIComponent(code)}/reopen`, { method: 'POST', body: { reason: 'Khách liên hệ quay lại đặt lịch mới' } });
      onToast(true, `Đã mở lại lịch ${code}`);
      load();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast(false, err.message);
    }
  };

  useEffect(() => { load(); }, [page, pageSize, status, refreshKey]);

  const submitAdd = async (e) => {
    e.preventDefault();
    try {
      await api('/api/v1/waitlist', { method: 'POST', body: { ...newForm, priority: Number(newForm.priority) } });
      onToast(true, 'Đã thêm khách vào Hàng chờ Waitlist');
      setShowAdd(false);
      load();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast(false, err.message);
    }
  };

  const submitPromote = async (e) => {
    e.preventDefault();
    try {
      const res = await api(`/api/v1/waitlist/${promoteItem.id}/promote`, { method: 'POST', body: promoteForm });
      onToast(true, `Đã xếp lịch thành công ${res.bookingCode} từ Waitlist`);
      setPromoteItem(null);
      load();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast(false, err.message);
    }
  };

  const cancelEntry = async (id) => {
    try {
      await api(`/api/v1/waitlist/${id}`, { method: 'DELETE' });
      onToast(true, 'Đã hủy khỏi hàng chờ');
      load();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast(false, err.message);
    }
  };

  useVinaPageExport(
    {
      title: 'Hàng chờ Slot trống (Waitlist) & No-Show',
      onExportExcel: () =>
        exportTable(
          'xlsx',
          'Hàng chờ Slot trống (Waitlist) & No-Show',
          ['Mã WL', 'Khách hàng', 'SĐT', 'Biển số', 'Dịch vụ', 'Ngày mong muốn', 'Khung giờ', 'Ưu tiên', 'Trạng thái', 'Mã hẹn'],
          (waitlist.items || []).map((w) => [w.code, w.customerName, w.phone, w.plate || '', w.serviceType, fmtDate(w.desiredDate), w.desiredTimeRange, w.priority, w.status, w.convertedBookingCode || '']),
          'minibooking-hang-cho-waitlist'
        ),
      onExportPdf: () =>
        exportTable(
          'pdf',
          'Hàng chờ Slot trống (Waitlist) & No-Show',
          ['Mã WL', 'Khách hàng', 'SĐT', 'Biển số', 'Dịch vụ', 'Ngày mong muốn', 'Khung giờ', 'Ưu tiên', 'Trạng thái', 'Mã hẹn'],
          (waitlist.items || []).map((w) => [w.code, w.customerName, w.phone, w.plate || '', w.serviceType, fmtDate(w.desiredDate), w.desiredTimeRange, w.priority, w.status, w.convertedBookingCode || '']),
          'minibooking-hang-cho-waitlist'
        )
    },
    [waitlist.items]
  );

  return (
    <div>
      <div className="card">
        <div className="card-header">
          <div>
            <h3 className="card-title">B5 · Xử lý Trễ hẹn, No-Show &amp; Giải phóng Slot Khoang ({lateList.length} trễ · {noShowList.length} No-Show)</h3>
            <div className="muted">Chủ động chuyển No-Show để nhả khoang, dời lịch khách trễ hoặc lấp slot trống từ Hàng chờ Waitlist</div>
          </div>
        </div>
        <div className="table-wrap" data-no-row-detail="true">
          <table>
            <thead>
              <tr>
                <th>Mã hẹn</th>
                <th>Khách hàng / SĐT</th>
                <th>Dịch vụ / Khoang</th>
                <th>Giờ hẹn</th>
                <th>Tình trạng</th>
                <th>Xử lý Điều phối</th>
              </tr>
            </thead>
            <tbody>
              {lateList.length === 0 && noShowList.length === 0 && (
                <tr><td colSpan={6} className="muted">Hiện không có lịch trễ hẹn hay No-Show cần xử lý.</td></tr>
              )}
              {lateList.map((a) => {
                const openLate = () => navigate(`/waitlist/${encodeURIComponent(a.code)}`, { state: { appointment: a } });
                return (
                  <tr key={`late-${a.code}`} data-no-row-detail="true" onClick={openLate} style={{ cursor: 'pointer' }}>
                    <td className="mono"><strong>{a.code}</strong></td>
                    <td><strong>{a.customerName}</strong><div className="muted mono">{a.phone}</div></td>
                    <td>{a.serviceType}<div className="muted">{a.bayCode || 'Chưa gán khoang'}</div></td>
                    <td className="tnum">{fmtDT(a.preferredAt)}</td>
                    <td><span className="badge warning">Quá giờ hẹn ({a.status})</span></td>
                    <td onClick={(e) => e.stopPropagation()}>
                      <div style={{ display: 'flex', gap: 5, flexWrap: 'wrap' }}>
                        <button type="button" className="btn xs ghost" onClick={openLate}>Chi tiết →</button>
                        {onOpenAction && <button type="button" className="btn xs ghost" onClick={() => onOpenAction(a, 'reschedule')}>Dời lịch</button>}
                        <button type="button" className="btn xs danger" onClick={() => markNoShow(a.code)}>Đánh dấu No-Show</button>
                      </div>
                    </td>
                  </tr>
                );
              })}
              {noShowList.map((a) => {
                const openNs = () => navigate(`/waitlist/${encodeURIComponent(a.code)}`, { state: { appointment: a } });
                return (
                  <tr key={`ns-${a.code}`} data-no-row-detail="true" onClick={openNs} style={{ cursor: 'pointer' }}>
                    <td className="mono"><strong>{a.code}</strong></td>
                    <td><strong>{a.customerName}</strong><div className="muted mono">{a.phone}</div></td>
                    <td>{a.serviceType}<div className="muted">{a.bayCode || 'Đã nhả slot'}</div></td>
                    <td className="tnum">{fmtDT(a.preferredAt)}</td>
                    <td><StatusBadge status={a.status} /></td>
                    <td onClick={(e) => e.stopPropagation()}>
                      <div style={{ display: 'flex', gap: 5, flexWrap: 'wrap' }}>
                        <button type="button" className="btn xs ghost" onClick={openNs}>Chi tiết →</button>
                        <button type="button" className="btn xs info" onClick={() => reopenNoShow(a.code)}>Mở lại lịch</button>
                        {waitlist.items.some((w) => w.status === 'Waiting') && (
                          <button type="button" className="btn xs success" onClick={() => setPromoteItem(waitlist.items.find((w) => w.status === 'Waiting'))}>
                            Lấp chỗ từ Waitlist
                          </button>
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

      <div className="card">
        <div className="card-header">
          <div>
            <h3 className="card-title">Hàng chờ Slot trống (Waitlist) &amp; Tự động Lấp chỗ (Auto-Backfill)</h3>
            <div className="muted">Khi có lịch hủy hoặc dời lịch, hệ thống tự đề xuất slot trống cho khách ưu tiên trong hàng chờ</div>
          </div>
          <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
            <select style={{ width: 160 }} value={status} onChange={(e) => { setPage(1); setStatus(e.target.value); }}>
              <option value="">Tất cả trạng thái</option>
              <option value="Waiting">Đang chờ slot</option>
              <option value="Offered">Đã mời nhận slot</option>
              <option value="Converted">Đã xếp lịch hẹn</option>
              <option value="Cancelled">Đã hủy</option>
            </select>
            <button type="button" className="btn sm" onClick={() => setShowAdd(true)}>
              <Icon name="plus" size={14} /> Thêm vào Waitlist
            </button>
          </div>
        </div>

        <div className="table-wrap" data-no-row-detail="true">
          <table>
            <thead>
              <tr>
                <th>Mã WL</th>
                <th>Khách hàng / SĐT</th>
                <th>Biển số</th>
                <th>Dịch vụ</th>
                <th>Ngày &amp; Khung mong muốn</th>
                <th>Ưu tiên</th>
                <th>Trạng thái</th>
                <th>Mã hẹn chuyển đổi</th>
                <th>Thao tác</th>
              </tr>
            </thead>
            <tbody>
              {waitlist.items.length === 0 && <tr><td colSpan={9} className="muted">Chưa có khách trong hàng chờ.</td></tr>}
              {waitlist.items.map((w) => {
                const openWl = () => navigate(`/waitlist/${encodeURIComponent(w.code || w.id)}`, { state: { waitlistItem: w } });
                return (
                  <tr key={w.id} data-no-row-detail="true" onClick={openWl} style={{ cursor: 'pointer' }}>
                    <td className="mono"><strong>{w.code}</strong></td>
                    <td><div><strong>{w.customerName}</strong></div><div className="muted mono">{w.phone}</div></td>
                    <td className="mono">{w.plate || '—'}</td>
                    <td>{w.serviceType}</td>
                    <td><div>{fmtDate(w.desiredDate)}</div><div className="muted">{w.desiredTimeRange}</div></td>
                    <td><span className={`badge ${w.priority === 1 ? 'danger' : 'info'}`}>Mức {w.priority}</span></td>
                    <td><StatusBadge status={w.status} /></td>
                    <td className="mono">{w.convertedBookingCode || '—'}</td>
                    <td onClick={(e) => e.stopPropagation()}>
                      <div style={{ display: 'flex', gap: 4, flexWrap: 'wrap' }}>
                        <button type="button" className="btn xs ghost" onClick={openWl}>Chi tiết →</button>
                        {(w.status === 'Waiting' || w.status === 'Offered') && (
                          <>
                            <button type="button" className="btn xs success" onClick={() => setPromoteItem(w)}>Xếp lịch ngay</button>
                            <button type="button" className="btn xs danger" onClick={() => cancelEntry(w.id)}>Hủy</button>
                          </>
                        )}
                      </div>
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
          <PaginationBar
            page={waitlist.page}
            pageSize={waitlist.pageSize}
            total={waitlist.total}
            totalPages={waitlist.totalPages}
            onPageChange={setPage}
            onPageSizeChange={(ps) => { setPageSize(ps); setPage(1); }}
          />
        </div>
      </div>

      <div className="card">
        <div className="card-header">
          <h3 className="card-title">Nhật ký Dời lịch, Hủy lịch &amp; Theo dõi thay đổi gần nhất</h3>
        </div>
        <div className="table-wrap" data-no-row-detail="true">
          <table>
            <thead>
              <tr>
                <th>Thời gian</th>
                <th>Mã lịch</th>
                <th>Hành động</th>
                <th>Từ → Sang</th>
                <th>Người thực hiện</th>
                <th>Mã lý do</th>
                <th>Chi tiết</th>
              </tr>
            </thead>
            <tbody>
              {(audits.items || []).map((l) => (
                <tr
                  key={l.id}
                  data-no-row-detail="true"
                  onClick={() => l.entityCode && onOpenDetail?.(l.entityCode)}
                  style={{ cursor: l.entityCode ? 'pointer' : undefined }}
                >
                  <td className="tnum">{fmtDT(l.createdAt)}</td>
                  <td className="mono"><strong>{l.entityCode}</strong></td>
                  <td><span className="badge primary">{l.action}</span></td>
                  <td className="mono">{l.fromStatus || '—'} → {l.toStatus || '—'}</td>
                  <td>{l.actor || '—'}</td>
                  <td className="mono">{l.reason || '—'}</td>
                  <td>{l.detail}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>

      {showAdd && (
        <Modal
          title="Thêm khách vào Hàng chờ (Waitlist)"
          onClose={() => setShowAdd(false)}
          footer={
            <>
              <button type="button" className="btn ghost" onClick={() => setShowAdd(false)}>Đóng</button>
              <button type="submit" form="wlAddForm" className="btn">Lưu vào hàng chờ</button>
            </>
          }
        >
          <form id="wlAddForm" onSubmit={submitAdd} className="form-grid">
            <div><label>Khách hàng *</label><input required value={newForm.customerName} onChange={(e) => setNewForm({ ...newForm, customerName: e.target.value })} /></div>
            <div><label>Số điện thoại *</label><input required value={newForm.phone} onChange={(e) => setNewForm({ ...newForm, phone: e.target.value })} /></div>
            <div><label>Biển số</label><input value={newForm.plate} onChange={(e) => setNewForm({ ...newForm, plate: e.target.value })} /></div>
            <div><label>Dịch vụ</label><input value={newForm.serviceType} onChange={(e) => setNewForm({ ...newForm, serviceType: e.target.value })} /></div>
            <div><label>Ngày mong muốn</label><input type="date" value={newForm.desiredDate} onChange={(e) => setNewForm({ ...newForm, desiredDate: e.target.value })} /></div>
            <div><label>Khung giờ mong muốn</label><input value={newForm.desiredTimeRange} onChange={(e) => setNewForm({ ...newForm, desiredTimeRange: e.target.value })} /></div>
            <div>
              <label>Độ ưu tiên</label>
              <select value={newForm.priority} onChange={(e) => setNewForm({ ...newForm, priority: e.target.value })}>
                <option value={1}>Mức 1 — VIP / Khẩn</option>
                <option value={2}>Mức 2 — Tiêu chuẩn</option>
                <option value={3}>Mức 3 — Linh hoạt</option>
              </select>
            </div>
            <div><label>Ghi chú</label><input value={newForm.note} onChange={(e) => setNewForm({ ...newForm, note: e.target.value })} /></div>
          </form>
        </Modal>
      )}

      {promoteItem && (
        <Modal
          title={`Xếp slot chính thức từ Waitlist ${promoteItem.code}`}
          onClose={() => setPromoteItem(null)}
          footer={
            <>
              <button type="button" className="btn ghost" onClick={() => setPromoteItem(null)}>Hủy</button>
              <button type="submit" form="wlPromoteForm" className="btn success">Tạo &amp; Xác nhận Lịch hẹn</button>
            </>
          }
        >
          <form id="wlPromoteForm" onSubmit={submitPromote} className="form-grid">
            <div><label>Thời gian hẹn chính thức *</label><input type="datetime-local" required value={promoteForm.preferredAt} onChange={(e) => setPromoteForm({ ...promoteForm, preferredAt: e.target.value })} /></div>
            <div>
              <label>Khoang dịch vụ *</label>
              <select value={promoteForm.bayCode} onChange={(e) => setPromoteForm({ ...promoteForm, bayCode: e.target.value })}>
                {bays.filter((b) => b.active).length === 0 && <option value="">-- Chưa có khoang sẵn sàng --</option>}
                {bays.filter((b) => b.active).map((b) => <option key={b.code} value={b.code}>{b.code} — {b.name}</option>)}
              </select>
            </div>
            <div>
              <label>Kỹ thuật viên *</label>
              <select value={promoteForm.engineer} onChange={(e) => setPromoteForm({ ...promoteForm, engineer: e.target.value })}>
                {engineers.filter((x) => x.active).length === 0 && <option value="">-- Chưa có KTV --</option>}
                {engineers.filter((x) => x.active).map((x) => <option key={x.code} value={x.name}>{x.code} — {x.name}</option>)}
              </select>
            </div>
            <div><label>CVDV tiếp nhận</label><input value={promoteForm.advisorName} onChange={(e) => setPromoteForm({ ...promoteForm, advisorName: e.target.value })} /></div>
          </form>
        </Modal>
      )}
    </div>
  );
}
