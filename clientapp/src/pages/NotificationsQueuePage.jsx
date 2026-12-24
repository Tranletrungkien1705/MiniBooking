import React, { useEffect, useState } from 'react';
import { api, exportTable, fmtDT } from '../api';
import { PaginationBar } from '../components/UiKit';
import { useVinaPageExport } from '../vinacore-ui';

export default function NotificationsQueuePage({ onToast, refreshKey }) {
  const [data, setData] = useState({ items: [], summary: {}, total: 0, page: 1, pageSize: 15, totalPages: 1 });
  const [status, setStatus] = useState('');
  const [type, setType] = useState('');
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(15);
  const [bypassQuiet, setBypassQuiet] = useState(true);
  const [loading, setLoading] = useState(true);

  const load = async () => {
    setLoading(true);
    try {
      const qs = new URLSearchParams({ page: String(page), pageSize: String(pageSize), ...(status ? { status } : {}), ...(type ? { type } : {}) });
      const res = await api(`/api/v1/notifications?${qs}`);
      setData(res);
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') onToast(false, e.message);
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => { load(); }, [page, pageSize, status, type, refreshKey]);

  const generateDue = async () => {
    try {
      const res = await api('/api/v1/notifications/generate-due', { method: 'POST', body: {} });
      onToast(true, `Đã quét và thêm ${res.generated} tin nhắn nhắc lịch T-24h / T-2h & CSKH vào hàng đợi`);
      load();
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') onToast(false, e.message);
    }
  };

  const act = async (id, action) => {
    try {
      const res = await api(`/api/v1/notifications/${id}/${action}`, { method: 'POST', body: { bypassQuietHours: bypassQuiet } });
      onToast(true, res.status === 'Sent' ? `Đã đánh dấu tin ${res.code} là đã gửi. App chưa nối cổng ZNS/SMS, hãy gửi tin cho khách bằng tay.` : `Tin ${res.code}: ${res.status}`);
      load();
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') onToast(false, e.message);
    }
  };

  const sum = data.summary || {};

  useVinaPageExport(
    {
      title: 'Hàng đợi Nhắc lịch Zalo ZNS & SMS Brandname',
      onExportExcel: () =>
        exportTable(
          'xlsx',
          'Hàng đợi Nhắc lịch Zalo ZNS & SMS Brandname',
          ['Mã', 'Kênh', 'Loại nhắc', 'Người nhận', 'SĐT', 'Chứng từ', 'Nội dung', 'Trạng thái'],
          (data.items || []).map((x) => [x.code, x.channel, x.notificationType, x.recipientName, x.phone, x.refEntityCode, x.payloadText, x.status]),
          'minibooking-hang-doi-zns-sms'
        ),
      onExportPdf: () =>
        exportTable(
          'pdf',
          'Hàng đợi Nhắc lịch Zalo ZNS & SMS Brandname',
          ['Mã', 'Kênh', 'Loại nhắc', 'Người nhận', 'SĐT', 'Chứng từ', 'Nội dung', 'Trạng thái'],
          (data.items || []).map((x) => [x.code, x.channel, x.notificationType, x.recipientName, x.phone, x.refEntityCode, x.payloadText, x.status]),
          'minibooking-hang-doi-zns-sms'
        )
    },
    [data.items]
  );

  return (
    <div>
      <div className="kpi-grid">
        <div className="kpi"><div className="kpi-label">Đang chờ gửi (Queued)</div><div className="kpi-val">{sum.queued ?? 0}</div><div className="kpi-sub">T-24h, T-2h, Waitlist &amp; CSKH</div></div>
        <div className="kpi"><div className="kpi-label">Đã đánh dấu gửi (Sent)</div><div className="kpi-val" style={{ color: 'var(--ok)' }}>{sum.sent ?? 0}</div><div className="kpi-sub">Tuân thủ Consent NĐ 13/2023</div></div>
        <div className="kpi"><div className="kpi-label">Lỗi cần gửi lại (Failed)</div><div className="kpi-val" style={{ color: 'var(--err)' }}>{sum.failed ?? 0}</div><div className="kpi-sub">Fallback Zalo ZNS → SMS Brandname</div></div>
      </div>

      <div className="card">
        <div className="card-header">
          <div>
            <h3 className="card-title">Hàng đợi Nhắc lịch Zalo ZNS &amp; SMS Brandname (Outbox Queue)</h3>
            <div className="muted">Kiểm soát khung giờ yên tĩnh NĐ 91/2020 (07:30–20:30) và dữ liệu cá nhân NĐ 13/2023</div>
          </div>
          <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', alignItems: 'center' }}>
            <label style={{ display: 'inline-flex', alignItems: 'center', gap: 5, margin: 0 }}>
              <input type="checkbox" checked={bypassQuiet} onChange={(e) => setBypassQuiet(e.target.checked)} /> Override khung giờ yên tĩnh
            </label>
            <button type="button" className="btn sm" onClick={generateDue}>Quét sinh nhắc T-24h / CSKH</button>
          </div>
        </div>

        <div className="filter-bar">
          <div className="f-item">
            <label>Trạng thái</label>
            <select value={status} onChange={(e) => { setPage(1); setStatus(e.target.value); }}>
              <option value="">Tất cả</option>
              <option value="Queued">Chờ gửi (Queued)</option>
              <option value="Sent">Đã đánh dấu gửi (Sent)</option>
              <option value="Failed">Lỗi (Failed)</option>
              <option value="SkippedQuietHours">Tạm hoãn NĐ91</option>
              <option value="Cancelled">Đã hủy</option>
            </select>
          </div>
          <div className="f-item">
            <label>Loại thông báo</label>
            <select value={type} onChange={(e) => { setPage(1); setType(e.target.value); }}>
              <option value="">Tất cả</option>
              <option value="T-24h">Nhắc trước 24h</option>
              <option value="T-2h">Nhắc trước 2h</option>
              <option value="CareReminder">Nhắc CSKH / Bảo dưỡng</option>
              <option value="WaitlistOffer">Mời lấp chỗ Waitlist</option>
              <option value="RecallAlert">Thông báo Triệu hồi</option>
            </select>
          </div>
        </div>

        <div className="table-wrap">
          <table>
            <thead>
              <tr><th>Mã / Kênh</th><th>Loại</th><th>Người nhận / SĐT</th><th>Mã gốc</th><th>Nội dung tin</th><th>Dự kiến / Đã gửi</th><th>Trạng thái</th><th>Thao tác</th></tr>
            </thead>
            <tbody>
              {loading && <tr><td colSpan={8} className="muted">Đang tải hàng đợi ZNS/SMS...</td></tr>}
              {!loading && data.items.length === 0 && <tr><td colSpan={8} className="muted">Không có tin nhắn phù hợp.</td></tr>}
              {data.items.map((n) => (
                <tr key={n.id}>
                  <td className="mono"><strong>{n.code}</strong><div><span className="badge info">{n.channel}</span></div></td>
                  <td><span className="badge primary">{n.notificationType}</span></td>
                  <td><strong>{n.recipientName}</strong><div className="muted mono">{n.phone}</div></td>
                  <td className="mono">{n.refEntityCode}</td>
                  <td style={{ maxWidth: 340 }}>{n.payloadText}{n.errorMessage && <div style={{ color: 'var(--err)', fontSize: 11 }}>{n.errorMessage}</div>}</td>
                  <td className="tnum">{fmtDT(n.sentAt || n.scheduledAt)}</td>
                  <td><span className={`badge ${n.status === 'Sent' ? 'success' : n.status === 'Failed' ? 'danger' : n.status === 'Queued' ? 'warning' : 'secondary'}`}>{n.status}</span></td>
                  <td>
                    <div style={{ display: 'flex', gap: 4 }}>
                      {n.status === 'Queued' && <button type="button" className="btn xs" onClick={() => act(n.id, 'send')}>Đánh dấu đã gửi</button>}
                      {(n.status === 'Failed' || n.status === 'SkippedQuietHours') && <button type="button" className="btn xs info" onClick={() => act(n.id, 'retry')}>Đánh dấu đã gửi</button>}
                      {n.status === 'Queued' && <button type="button" className="btn xs danger" onClick={() => act(n.id, 'cancel')}>Hủy</button>}
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
          <PaginationBar page={data.page} pageSize={data.pageSize} total={data.total} totalPages={data.totalPages} onPageChange={setPage} onPageSizeChange={(ps) => { setPageSize(ps); setPage(1); }} />
        </div>
      </div>
    </div>
  );
}