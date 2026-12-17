import React, { useEffect, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { api, exportTable, fmtDT, fmtMoney } from '../api';
import { Icon, PaginationBar, StatusBadge, SvgBarChart, SvgDonutChart } from '../components/UiKit';
import { useVinaPageExport, VinaWorkflowMap } from '../vinacore-ui';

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
  const lateAndNoShow = (stats?.noShow || 0) + (stats?.latePending || 0);

  useVinaPageExport(
    {
      title: 'Bảng điều hành Xưởng & Hàng đợi Lịch hẹn',
      onExportExcel: () =>
        exportTable(
          'xlsx',
          'Bảng điều hành Xưởng & Hàng đợi Lịch hẹn',
          ['Mã hẹn', 'Khách hàng', 'Biển số', 'Dịch vụ', 'Giờ hẹn', 'Khoang', 'KTV', 'Dự toán', 'Trạng thái'],
          (appts.items || []).map((a) => [a.code, a.customerName, a.plate || '', a.serviceType, fmtDT(a.preferredAt), a.bayCode || '', a.engineer || '', a.estimatedCost, a.statusText]),
          'minibooking-bang-dieu-hanh-xuong'
        ),
      onExportPdf: () =>
        exportTable(
          'pdf',
          'Bảng điều hành Xưởng & Hàng đợi Lịch hẹn',
          ['Mã hẹn', 'Khách hàng', 'Biển số', 'Dịch vụ', 'Giờ hẹn', 'Khoang', 'KTV', 'Dự toán', 'Trạng thái'],
          (appts.items || []).map((a) => [a.code, a.customerName, a.plate || '', a.serviceType, fmtDT(a.preferredAt), a.bayCode || '', a.engineer || '', a.estimatedCost, a.statusText]),
          'minibooking-bang-dieu-hanh-xuong'
        )
    },
    [appts.items]
  );

  const workflowSteps = [
    {
      id: 'B1',
      stepNo: 1,
      phase: 'input',
      title: 'Tiếp nhận Lịch hẹn / Lái thử',
      subtitle: 'Ghi nhận đặt hẹn bảo dưỡng, sửa chữa & lái thử từ Hotline/Portal',
      role: 'CSKH',
      count: (stats?.requested || 0) + (stats?.testDrivesOpen || 0),
      countLabel: 'lịch mới/TD',
      status: (stats?.requested || 0) > 0 ? 'warn' : 'ok',
      route: '/appointments?status=Requested'
    },
    {
      id: 'B2',
      stepNo: 2,
      phase: 'input',
      title: 'Kiểm tra Slot Khoang & Lịch KTV',
      subtitle: 'So khớp công suất cầu nâng, ca trực KTV & chống trùng khung giờ',
      role: 'Điều phối',
      count: stats?.baysActive ?? 0,
      countLabel: `khoang · ${stats?.engineersActive ?? 0} KTV`,
      status: 'ok',
      route: '/dispatch',
      passLabel: 'Còn slot → Gửi nhắc hẹn',
      passRoute: '/notifications',
      failLabel: 'Kín khoang → Hàng chờ Waitlist',
      failRoute: '/waitlist'
    },
    {
      id: 'B3',
      stepNo: 3,
      phase: 'process',
      title: 'Xác nhận Lịch & Nhắc hẹn tự động',
      subtitle: 'Gửi xác nhận SMS/Zalo ZNS T-24h/T-2h & nhắc bảo dưỡng định kỳ',
      role: 'CSKH',
      count: stats?.confirmed ?? 0,
      pendingCount: stats?.notificationsQueued ?? 0,
      countLabel: 'chờ ZNS',
      status: (stats?.notificationsQueued || 0) > 0 ? 'warn' : 'ok',
      route: '/notifications',
      passLabel: 'Đã xác nhận → Check-in Xưởng',
      passRoute: '/dispatch',
      failLabel: 'Khách báo hủy / Dời lịch',
      failRoute: '/noshow-waitlist'
    },
    {
      id: 'B4',
      stepNo: 4,
      phase: 'process',
      title: 'Tiếp đón Check-in & Gantt Khoang',
      subtitle: 'Đón xe đúng giờ hẹn, gán khoang/KTV trên bảng Gantt trực quan',
      role: 'Cố vấn DV',
      count: inProgressTotal,
      countLabel: 'xe tại xưởng',
      status: 'ok',
      route: '/dispatch'
    },
    {
      id: 'B5',
      stepNo: 5,
      phase: 'approve',
      title: 'Xử lý Trễ hẹn / No-Show & Danh sách chờ',
      subtitle: 'Chuyển No-Show, dời lịch & lấp chỗ tự động từ Waitlist ưu tiên',
      role: 'Điều phối',
      pendingCount: lateAndNoShow + (stats?.waitlisted || 0),
      countLabel: 'trễ/chờ',
      status: lateAndNoShow > 0 ? 'danger' : (stats?.waitlisted || 0) > 0 ? 'warn' : 'ok',
      route: '/waitlist',
      passLabel: 'Lấp chỗ từ Waitlist → Gantt',
      passRoute: '/dispatch',
      failLabel: 'Đánh dấu No-Show / Hủy hẹn',
      failRoute: '/noshow-waitlist'
    },
    {
      id: 'B6',
      stepNo: 6,
      phase: 'finance',
      title: 'Kiểm tra Recall & Chuyển mở Lệnh RO',
      subtitle: 'Quét VIN dính triệu hồi an toàn & cấp số RO đưa xe vào sửa chữa',
      role: 'Kỹ thuật',
      pendingCount: stats?.recallPending ?? 0,
      countLabel: 'Recall/RO',
      status: (stats?.recallPending || 0) > 0 ? 'warn' : 'ok',
      route: '/recall-booking',
      passLabel: 'Đạt an toàn → Báo cáo Show-Up',
      passRoute: '/reports',
      failLabel: 'Dính Recall → Tra cứu VIN xe',
      failRoute: '/masters/vehicles'
    },
    {
      id: 'B7',
      stepNo: 7,
      phase: 'done',
      title: 'Hiệu suất Khoang & Tỷ lệ Show-Up',
      subtitle: 'Đo Utilization% khoang, năng suất KTV & tỷ lệ khách đến đúng hẹn',
      role: 'Quản lý',
      count: stats?.showUpRatePct != null ? `${stats.showUpRatePct}%` : '100%',
      countLabel: `Show-Up · ${stats?.done ?? 0} xong`,
      status: 'ok',
      route: '/reports'
    }
  ];

  return (
    <div>
      <VinaWorkflowMap
        title="Luồng Điều phối Lịch hẹn Xưởng & Lái thử (7 Bước Đầu – Cuối)"
        subtitle="Theo dõi số liệu sống từ Tiếp nhận lịch → Gantt Khoang → Nhắc ZNS → No-Show/Waitlist → Recall/RO → Show-Up%."
        steps={workflowSteps}
        activeStepId="B1"
        onSelectStep={(step) => step?.route && nav(step.route)}
      />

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
