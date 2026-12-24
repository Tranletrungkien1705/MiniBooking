import React, { useCallback, useEffect, useMemo, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { api, exportTable, fmtDT, fmtMoney } from '../api';
import { Icon, PaginationBar, StatusBadge } from '../components/UiKit';
import { VinaScene } from '../scene/VinaScene';
import { useVinaPageExport, VinaWorkflowMap } from '../vinacore-ui';

// Mặt số vẽ bằng canvas nên phải có phông trước khi vẽ.
const loadClock = () => Promise.all([import('../scene/clockhall.js'), document.fonts?.load('600 40px "Josefin Sans Variable"', '12').catch(() => null)]).then(([m]) => m);
const HOURS = [8, 9, 10, 11, 12, 13, 14, 15, 16, 17];
const GONE = ['Cancelled', 'NoShow', 'Rescheduled'];
const WAITING = ['Requested', 'Confirmed'];
const ymd = (d) => `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
const hhmm = (v) => new Date(v).toTimeString().slice(0, 5);

/** Một mảng số liệu tự tải: hỏng mảng nào báo ở mảng đó. */
function useFeed(url, refreshKey) {
  const [feed, setFeed] = useState({ data: null, error: '' });
  const reload = useCallback(() => {
    setFeed((f) => ({ ...f, error: '' }));
    api(url).then((data) => setFeed({ data, error: '' })).catch((e) => { if (e.message !== 'AUTH_REQUIRED') setFeed((f) => ({ ...f, error: e.message })); });
  }, [url]);
  useEffect(() => { reload(); }, [reload, refreshKey]);
  return { ...feed, reload };
}

const Retry = ({ feed }) => feed.error ? <p className="ck-err" role="alert">Chưa tải được: {feed.error} <button type="button" onClick={feed.reload}>Thử lại</button></p> : null;
const Num = ({ v }) => v == null ? <i className="ck-wait" aria-label="Đang tải" /> : v;

export default function DashboardPage({ onOpenNew, onOpenDetail, onOpenAction, onToast, refreshKey }) {
  const nav = useNavigate();
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(15);
  const today = ymd(new Date());
  const statsFeed = useFeed('/api/stats', refreshKey);
  const dayFeed = useFeed(`/api/calendar?date=${today}`, refreshKey);
  const listFeed = useFeed(`/api/appointments?page=${page}&pageSize=${pageSize}`, refreshKey);
  const stats = statsFeed.data;
  const appts = listFeed.data || { items: [], total: 0, page: 1, pageSize, totalPages: 1 };
  const loading = !listFeed.data && !listFeed.error;

  const day = useMemo(() => {
    const live = (dayFeed.data?.slots || []).filter((x) => !GONE.includes(x.status));
    const hours = HOURS.map((h) => live.filter((x) => new Date(x.time).getHours() === h).length);
    const ahead = live.filter((x) => WAITING.includes(x.status) && new Date(x.time) >= new Date());
    const late = live.filter((x) => WAITING.includes(x.status) && new Date(x.time) < new Date());
    return { live, hours, ahead, late, scene: { hours, total: live.length, next: ahead[0] ? hhmm(ahead[0].time) : '' } };
  }, [dayFeed.data]);
  const pairs = [0, 2, 4, 6, 8].map((i) => ({ label: `${HOURS[i]} đến ${HOURS[i] + 2} giờ`, note: `${day.hours[i] + day.hours[i + 1]} lịch hẹn` }));
  const openDay = () => nav(`/appointments?date=${today}`);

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
      count: stats?.showUpRatePct != null ? `${stats.showUpRatePct}%` : '—',
      countLabel: `Show-Up · ${stats?.done ?? 0} xong`,
      status: 'ok',
      route: '/reports'
    }
  ];

  const todo = [
    { n: stats?.requested, text: 'lịch chờ xác nhận', to: '/appointments?status=Requested' },
    { n: stats?.latePending, text: 'lịch quá giờ, khách chưa tới', to: '/noshow-waitlist' },
    { n: stats?.waitlisted, text: 'khách chờ khoang trống', to: '/waitlist' },
    { n: stats?.notificationsQueued, text: 'tin nhắc hẹn chưa xử lý', to: '/notifications' },
    { n: stats?.recallPending, text: 'xe triệu hồi chưa xong', to: '/recall-booking' }
  ];

  return (
    <div className="ck" data-dash="san-khau">
      <section className="ck-stage" aria-label="Lịch hẹn hôm nay">
        <VinaScene load={loadClock} data={day.scene} items={pairs} onPick={openDay} label="Đồng hồ lịch hẹn theo khung giờ" />
        <div className="ck-hero">
          <h1>Lịch hẹn<br />hôm nay</h1>
          <strong className="ck-big"><Num v={dayFeed.data ? day.live.length : null} /></strong>
          <Retry feed={dayFeed} />
          {dayFeed.data && <p>{day.ahead[0] ? `${hhmm(day.ahead[0].time)}, ${day.ahead[0].customerName}, ${day.ahead[0].serviceType}` : 'Không còn khách chờ đến trong hôm nay.'}</p>}
          <button type="button" className="ck-cta" onClick={() => onOpenNew()}>Đặt lịch mới</button>
        </div>
        <dl className="ck-side">
          <div><dt>Xe đang ở xưởng</dt><dd><Num v={stats ? inProgressTotal : null} /></dd></div>
          <div><dt>Khách đến đúng hẹn</dt><dd><Num v={stats ? (stats.showUpRatePct == null ? 'Chưa có' : `${stats.showUpRatePct}%`) : null} /></dd></div>
          <div><dt>Khoang và thợ sẵn sàng</dt><dd><Num v={stats ? `${stats.baysActive} / ${stats.engineersActive}` : null} /></dd></div>
          <Retry feed={statsFeed} />
        </dl>
      </section>

      <section className="ck-todo" aria-label="Việc cần làm ngay">
        <h2>Cần làm ngay</h2>
        <ul>
          {todo.map((x) => (
            <li key={x.to}><button type="button" className={x.n ? 'is-due' : ''} onClick={() => nav(x.to)}><strong><Num v={stats ? x.n : null} /></strong><span>{x.text}</span></button></li>
          ))}
        </ul>
      </section>

      <section className="ck-day" aria-label="Diễn biến trong ngày">
        <h2>Trong ngày</h2>
        {dayFeed.data && !day.live.length && <p className="muted">Hôm nay chưa có lịch hẹn nào.</p>}
        <ol>
          {day.live.slice(0, 12).map((x) => (
            <li key={x.code} className={`${WAITING.includes(x.status) ? '' : 'is-in'} ${day.late.includes(x) ? 'is-late' : ''}`}>
              <button type="button" onClick={() => onOpenDetail(x.code)}><time>{hhmm(x.time)}</time><strong>{x.customerName}</strong><span>{x.serviceType}</span><em>{x.statusText}</em></button>
            </li>
          ))}
        </ol>
      </section>

      <div className="card">
        <div className="card-header">
          <div>
            <h2 className="ck-h2">Lịch hẹn mới nhất</h2>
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
              {listFeed.error && <tr><td colSpan={10}><Retry feed={listFeed} /></td></tr>}
              {!loading && !listFeed.error && appts.items.length === 0 && (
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

      <VinaWorkflowMap
        title="Luồng lịch hẹn 7 bước"
        steps={workflowSteps}
        activeStepId="B1"
        onSelectStep={(step) => step?.route && nav(step.route)}
      />
    </div>
  );
}
