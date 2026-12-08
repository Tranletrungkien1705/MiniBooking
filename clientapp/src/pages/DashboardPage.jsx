import React, { useEffect, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { api, fmtDT, fmtMoney } from '../api';
import { Icon, PaginationBar, StatusBadge, SvgBarChart, SvgDonutChart, TableExportButtons } from '../components/UiKit';

export default function DashboardPage({ onOpenNew, onOpenDetail, onOpenAction, onToast, refreshKey }) {
  const nav = useNavigate();
  const [stats, setStats] = useState(null);
  const [appts, setAppts] = useState({ items: [], total: 0, page: 1, pageSize: 15, totalPages: 1 });
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(15);
  const [loading, setLoading] = useState(true);

  const load = async () => {
    setLoading(true);
    try {
      const [s, a] = await Promise.all([
        api('/api/stats'),
        api(`/api/appointments?page=${page}&pageSize=${pageSize}`)
      ]);
      setStats(s);
      setAppts(a);
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') onToast(false, e.message);
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => { load(); }, [page, pageSize, refreshKey]);

  const inProgressTotal = (stats?.checkedIn || 0) + (stats?.assigned || 0) + (stats?.inService || 0) + (stats?.qualityCheck || 0) + (stats?.readyForPickup || 0);

  return (
    <div>
      <div className="kpi-grid">
        <div className="kpi" style={{ cursor: 'pointer' }} onClick={() => nav('/appointments')}>
          <div className="kpi-top"><span className="kpi-label">Tổng lịch hẹn</span><span className="kpi-icon"><Icon name="calendar" /></span></div>
          <div className="kpi-val">{stats?.total ?? '—'}</div>
          <div className="kpi-sub">Chờ xác nhận: {stats?.requested ?? 0} · Đã xác nhận: {stats?.confirmed ?? 0}</div>
        </div>
        <div className="kpi" style={{ cursor: 'pointer' }} onClick={() => nav('/dispatch')}>
          <div className="kpi-top"><span className="kpi-label">Đang xử lý tại xưởng</span><span className="kpi-icon"><Icon name="wrench" /></span></div>
          <div className="kpi-val">{inProgressTotal}</div>
          <div className="kpi-sub">RO: {stats?.checkedIn ?? 0} · Đang sửa: {stats?.inService ?? 0} · QC: {stats?.qualityCheck ?? 0}</div>
        </div>
        <div className="kpi" style={{ cursor: 'pointer' }} onClick={() => nav('/reports')}>
          <div className="kpi-top"><span className="kpi-label">Hoàn tất &amp; No-Show</span><span className="kpi-icon"><Icon name="chart" /></span></div>
          <div className="kpi-val">{stats?.done ?? 0}</div>
          <div className="kpi-sub">No-Show: {stats?.noShow ?? 0} · Hủy: {stats?.cancelled ?? 0}</div>
        </div>
        <div className="kpi" style={{ cursor: 'pointer' }} onClick={() => nav('/waitlist')}>
          <div className="kpi-top"><span className="kpi-label">Hàng chờ Waitlist</span><span className="kpi-icon"><Icon name="clock" /></span></div>
          <div className="kpi-val">{stats?.waitlisted ?? 0}</div>
          <div className="kpi-sub">Khoang active: {stats?.baysActive ?? 0} · KTV: {stats?.engineersActive ?? 0}</div>
        </div>
        <div className="kpi" style={{ cursor: 'pointer' }} onClick={() => nav('/care')}>
          <div className="kpi-top"><span className="kpi-label">Nhắc bảo dưỡng đến hạn</span><span className="kpi-icon"><Icon name="bell" /></span></div>
          <div className="kpi-val">{stats?.careDue ?? 0}</div>
          <div className="kpi-sub">Theo dõi mốc 5k / 10k / 20k km</div>
        </div>
      </div>

      <div className="charts-grid">
        <div className="card">
          <div className="card-header">
            <h3 className="card-title">Phân bổ mật độ lịch hẹn theo khung giờ</h3>
            <button type="button" className="btn xs ghost" onClick={() => nav('/dispatch')}>Mở Bảng điều phối Khoang</button>
          </div>
          <SvgBarChart data={stats?.byHour || []} xKey="hour" yKey="count" color="#0f766e" />
        </div>
        <div className="card">
          <div className="card-header">
            <h3 className="card-title">Cơ cấu trạng thái vòng đời lịch hẹn</h3>
            <button type="button" className="btn xs ghost" onClick={() => nav('/reports')}>Xem Báo cáo BI</button>
          </div>
          <SvgDonutChart
            slices={[
              { label: 'Chờ xác nhận (Booked)', value: stats?.requested || 0, color: '#d97706' },
              { label: 'Đã xác nhận (SMS/ZNS)', value: stats?.confirmed || 0, color: '#0284c7' },
              { label: 'Đang làm tại xưởng (RO)', value: inProgressTotal, color: '#7c3aed' },
              { label: 'Hoàn tất (Completed)', value: stats?.done || 0, color: '#059669' },
              { label: 'Hủy / No-Show', value: (stats?.cancelled || 0) + (stats?.noShow || 0), color: '#dc2626' }
            ]}
          />
        </div>
      </div>

      <div className="card">
        <div className="card-header">
          <div>
            <h3 className="card-title">Hàng đợi Điều phối Xưởng gần nhất</h3>
            <div className="muted">Nhấn vào dòng để xem Pipeline 8 bước &amp; lịch sử chuyển trạng thái</div>
          </div>
          <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
            <TableExportButtons
              title="HangDoiLichHen"
              columns={['Mã hẹn', 'Khách hàng', 'Biển số', 'Dịch vụ', 'Giờ hẹn', 'Khoang', 'KTV', 'Dự toán', 'Trạng thái']}
              rows={(appts.items || []).map((a) => [a.code, a.customerName, a.plate || '', a.serviceType, fmtDT(a.preferredAt), a.bayCode || '', a.engineer || '', a.estimatedCost, a.statusText])}
              onToast={onToast}
            />
            <button type="button" className="btn sm" onClick={() => onOpenNew()}>
              <Icon name="plus" size={14} /> Đặt lịch mới
            </button>
          </div>
        </div>

        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Mã hẹn</th>
                <th>Khách hàng / SĐT</th>
                <th>Biển số</th>
                <th>Dịch vụ</th>
                <th>Giờ hẹn</th>
                <th>Khoang / KTV</th>
                <th>Số RO</th>
                <th>Dự toán</th>
                <th>Trạng thái</th>
                <th>Thao tác</th>
              </tr>
            </thead>
            <tbody>
              {loading && (
                <tr><td colSpan={10} className="muted">Đang tải dữ liệu...</td></tr>
              )}
              {!loading && appts.items.length === 0 && (
                <tr><td colSpan={10} className="muted">Chưa có lịch hẹn nào.</td></tr>
              )}
              {appts.items.map((a) => (
                <tr key={a.code} style={{ cursor: 'pointer' }} onClick={() => onOpenDetail(a.code)}>
                  <td className="mono"><strong>{a.code}</strong></td>
                  <td><div><strong>{a.customerName}</strong></div><div className="muted mono">{a.phone}</div></td>
                  <td className="mono">{a.plate || '—'}</td>
                  <td>{a.serviceType}</td>
                  <td className="tnum">{fmtDT(a.preferredAt)}</td>
                  <td><div>{a.bayCode || '—'}</div><div className="muted">{a.engineer || 'Chưa gán'}</div></td>
                  <td className="mono">{a.roNo || '—'}</td>
                  <td className="tnum">{fmtMoney(a.estimatedCost)}</td>
                  <td><StatusBadge status={a.status} /></td>
                  <td onClick={(e) => e.stopPropagation()}>
                    <div style={{ display: 'flex', gap: 4 }}>
                      {a.status === 'Requested' && <button type="button" className="btn xs info" onClick={() => onOpenAction(a, 'confirm')}>Xác nhận</button>}
                      {a.status === 'Confirmed' && <button type="button" className="btn xs" onClick={() => onOpenAction(a, 'checkin')}>Check-in</button>}
                      {['CheckedIn', 'AssignedBayAndTech', 'InService', 'QualityCheck', 'ReadyForPickup'].includes(a.status) && (
                        <button type="button" className="btn xs success" onClick={() => onOpenAction(a, 'done')}>Hoàn tất</button>
                      )}
                      <button type="button" className="btn xs ghost" onClick={() => onOpenDetail(a.code)}>Chi tiết</button>
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
          <PaginationBar
            page={appts.page}
            pageSize={appts.pageSize}
            total={appts.total}
            totalPages={appts.totalPages}
            onPageChange={setPage}
            onPageSizeChange={(ps) => { setPageSize(ps); setPage(1); }}
          />
        </div>
      </div>
    </div>
  );
}
