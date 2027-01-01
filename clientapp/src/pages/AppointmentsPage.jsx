import React, { useEffect, useMemo, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { api, downloadExport, exportTable, fmtDT, fmtMoney } from '../api';
import SlaAutomationDrawer from '../components/SlaAutomationDrawer';
import DuplicateMergeModal, { DuplicateScannerBanner } from '../components/DuplicateMergeModal';
import { Icon, PaginationBar, StatusBadge } from '../components/UiKit';
import { useVinaPageExport, VinaSavedViewsBar } from '../vinacore-ui';
import { BookingPending } from '../components/bookingMotion.jsx';

export default function AppointmentsPage({ onOpenNew, onOpenDetail, onOpenAction, onToast, refreshKey }) {
  const [searchParams] = useSearchParams();
  const initialStatus = searchParams.get('status') || '';
  const [data, setData] = useState({ items: [], total: 0, page: 1, pageSize: 25, totalPages: 1 });
  const [filters, setFilters] = useState({ q: '', status: initialStatus, dealer: '', date: searchParams.get('date') || '' });
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(25);
  const [loading, setLoading] = useState(true);
  const [applyTick, setApplyTick] = useState(0);
  const [slaOpen, setSlaOpen] = useState(false);
  const [dupOpen, setDupOpen] = useState(false);
  const [dupRefreshTick, setDupRefreshTick] = useState(0);

  const load = async () => {
    setLoading(true);
    try {
      const qs = new URLSearchParams({
        page: String(page),
        pageSize: String(pageSize),
        ...(filters.q ? { q: filters.q } : {}),
        ...(filters.status ? { status: filters.status } : {}),
        ...(filters.dealer ? { dealer: filters.dealer } : {}),
        ...(filters.date ? { date: filters.date } : {})
      });
      const res = await api(`/api/appointments?${qs}`);
      setData(res);
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') onToast(false, e.message);
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    const st = searchParams.get('status') || '';
    setFilters((f) => (f.status === st ? f : { ...f, status: st }));
  }, [searchParams]);

  useEffect(() => { load(); }, [page, pageSize, filters.status, filters.dealer, filters.date, applyTick, refreshKey]);

  const savedViewFilters = useMemo(() => ({
    q: filters.q,
    status: filters.status,
    dealer: filters.dealer,
    date: filters.date
  }), [filters]);

  const todayIso = new Date().toISOString().slice(0, 10);
  const builtInViews = useMemo(() => [
    { id: 'appt_requested', name: 'Chờ xác nhận', filters: { q: '', status: 'Requested', dealer: '', date: '' } },
    { id: 'appt_confirmed', name: 'Đã xác nhận', filters: { q: '', status: 'Confirmed', dealer: '', date: '' } },
    { id: 'appt_inservice', name: 'Đang sửa chữa', filters: { q: '', status: 'InService', dealer: '', date: '' } },
    { id: 'appt_noshow', name: 'No-Show', filters: { q: '', status: 'NoShow', dealer: '', date: '' } },
    { id: 'appt_today', name: 'Lịch hôm nay', filters: { q: '', status: '', dealer: '', date: todayIso } }
  ], [todayIso]);

  const applySavedView = (vf) => {
    setFilters({
      q: vf?.q || '',
      status: vf?.status || '',
      dealer: vf?.dealer || '',
      date: vf?.date || ''
    });
    setPage(1);
    setApplyTick((t) => t + 1);
  };

  const resetSavedView = () => {
    setFilters({ q: '', status: '', dealer: '', date: searchParams.get('date') || '' });
    setPage(1);
    setApplyTick((t) => t + 1);
  };

  const quickStep = async (url, msg) => {
    try {
      await api(url, { method: 'POST', body: {} });
      onToast(true, msg);
      load();
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') onToast(false, e.message);
    }
  };

  const handleDeposit = async (a) => {
    const act = a.depositStatus === 'Held' ? 'Apply' : 'Hold';
    const amt = act === 'Hold' ? Number(window.prompt(`Nhập tiền cọc cho ${a.code} (VND):`, String(a.depositAmount || 500000)) || 0) : a.depositAmount;
    if (act === 'Hold' && amt <= 0) return;
    try {
      await api(`/api/appointments/${encodeURIComponent(a.code)}/deposit`, { method: 'POST', body: { action: act, amount: amt, note: 'Thu ngân quầy' } });
      onToast(true, `Đã cập nhật tiền cọc ${a.code} (${act})`);
      load();
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') onToast(false, e.message);
    }
  };

  useVinaPageExport(
    {
      title: 'Danh sách Lịch hẹn Xưởng dịch vụ',
      onExportExcel: () =>
        exportTable(
          'xlsx',
          'Danh sách Lịch hẹn Xưởng dịch vụ',
          ['Mã hẹn', 'Khách hàng', 'SĐT', 'Biển số', 'Dịch vụ', 'Giờ hẹn', 'Chi nhánh', 'Khoang', 'KTV', 'Số RO', 'Dự toán', 'Trạng thái'],
          (data.items || []).map((a) => [a.code, a.customerName, a.phone, a.plate || '', a.serviceType, fmtDT(a.preferredAt), a.dealerCode, a.bayCode || '', a.engineer || '', a.roNo || '', a.estimatedCost, a.statusText]),
          'minibooking-danh-sach-lich-hen'
        ),
      onExportPdf: () =>
        exportTable(
          'pdf',
          'Danh sách Lịch hẹn Xưởng dịch vụ',
          ['Mã hẹn', 'Khách hàng', 'SĐT', 'Biển số', 'Dịch vụ', 'Giờ hẹn', 'Chi nhánh', 'Khoang', 'KTV', 'Số RO', 'Dự toán', 'Trạng thái'],
          (data.items || []).map((a) => [a.code, a.customerName, a.phone, a.plate || '', a.serviceType, fmtDT(a.preferredAt), a.dealerCode, a.bayCode || '', a.engineer || '', a.roNo || '', a.estimatedCost, a.statusText]),
          'minibooking-danh-sach-lich-hen'
        )
    },
    [data.items]
  );

  return (
    <div className="card mb-appointments">
      <div className="card-header">
        <div>
          <h3 className="card-title">Quản lý Lịch hẹn &amp; Máy trạng thái 8 bước (Appointment-to-Bay)</h3>
          <div className="muted">Booked → Confirmed (SMS/ZNS) → CheckedIn (RO) → AssignedBayAndTech → InService → QC → ReadyForPickup → Completed / NoShow / Cancelled</div>
        </div>
        <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
          <button type="button" className="btn sm ghost" onClick={() => setDupOpen(true)}>
            <Icon name="users" size={14} /> Quét &amp; Gộp trùng KH
          </button>
          <button type="button" className="btn sm ghost" onClick={() => setSlaOpen(true)}>
            <Icon name="bell" size={14} /> Quy tắc SLA &amp; Tự động hóa
          </button>
          <button type="button" className="btn sm" onClick={() => onOpenNew()}>
            <Icon name="plus" size={14} /> Đặt lịch mới
          </button>
        </div>
      </div>

      <DuplicateScannerBanner
        refreshKey={refreshKey + dupRefreshTick}
        onOpenScanner={() => setDupOpen(true)}
        onToast={onToast}
      />

      <div style={{ marginBottom: 10 }}>
        <VinaSavedViewsBar
          appCode="minibooking"
          screenKey="appointments"
          apiBaseUrl="/api/v1/saved-views"
          currentFilters={savedViewFilters}
          defaultViews={builtInViews}
          onApplyView={applySavedView}
          onResetFilters={resetSavedView}
        />
      </div>

      <div className="filter-bar">
        <div className="f-item" style={{ flex: 2 }}>
          <label>Tìm kiếm (Mã hẹn, Tên, SĐT, Biển số, RO)</label>
          <input
            value={filters.q}
            onChange={(e) => setFilters({ ...filters, q: e.target.value })}
            onKeyDown={(e) => { if (e.key === 'Enter') { setPage(1); load(); } }}
            placeholder="Nhập từ khóa và nhấn Enter..."
          />
        </div>
        <div className="f-item">
          <label>Trạng thái</label>
          <select value={filters.status} onChange={(e) => { setPage(1); setFilters({ ...filters, status: e.target.value }); }}>
            <option value="">Tất cả trạng thái</option>
            <option value="Requested">Đã đặt (Booked)</option>
            <option value="Confirmed">Đã xác nhận (SMS/ZNS)</option>
            <option value="CheckedIn">Đã Check-in (RO)</option>
            <option value="AssignedBayAndTech">Đã gán Khoang &amp; KTV</option>
            <option value="InService">Đang sửa chữa</option>
            <option value="QualityCheck">Kiểm tra QC</option>
            <option value="ReadyForPickup">Sẵn sàng giao xe</option>
            <option value="Done">Hoàn tất</option>
            <option value="NoShow">No-Show</option>
            <option value="Cancelled">Đã hủy</option>
          </select>
        </div>
        <div className="f-item">
          <label>Chi nhánh</label>
          <select value={filters.dealer} onChange={(e) => { setPage(1); setFilters({ ...filters, dealer: e.target.value }); }}>
            <option value="">Tất cả chi nhánh</option>
            <option value="VN001">VN001 - Cầu Giấy</option>
            <option value="VN002">VN002 - Long Biên</option>
            <option value="VN003">VN003 - Quận 7</option>
          </select>
        </div>
        <div className="f-item">
          <label>Ngày hẹn</label>
          <input type="date" value={filters.date} onChange={(e) => { setPage(1); setFilters({ ...filters, date: e.target.value }); }} />
        </div>
        <button type="button" className="btn sm" onClick={() => { setPage(1); load(); }}>Tìm kiếm</button>
      </div>

      <div className="table-wrap" data-no-row-detail="true" aria-busy={loading}>
        <table>
          <thead>
            <tr>
              <th>Mã hẹn</th>
              <th>Khách hàng / SĐT</th>
              <th>Xe / Biển số</th>
              <th>Dịch vụ / Thời lượng</th>
              <th>Thời gian hẹn</th>
              <th>Khoang / KTV</th>
              <th>RO / CVDV</th>
              <th>Dự toán / Thực thu</th>
              <th>Trạng thái</th>
              <th>Chuyển trạng thái</th>
            </tr>
          </thead>
          <tbody>
            {loading && <tr><td colSpan={10}><BookingPending compact label="Đang tải danh sách lịch hẹn…" /></td></tr>}
            {!loading && data.items.length === 0 && <tr><td colSpan={10} className="muted">Không có lịch hẹn nào khớp bộ lọc.</td></tr>}
            {data.items.map((a) => (
              <tr key={a.code} data-no-row-detail="true" onClick={() => onOpenDetail(a.code)} style={{ cursor: 'pointer' }}>
                <td>
                  <div className="mono"><strong>{a.code}</strong></div>
                  <div className="muted" style={{ fontSize: 11 }}>{a.dealerCode} · {a.channelCode}</div>
                </td>
                <td>
                  <div><strong>{a.customerName}</strong></div>
                  <div className="muted mono">{a.phone}</div>
                </td>
                <td>
                  <div className="mono"><strong>{a.plate || '—'}</strong></div>
                  <div className="muted mono" style={{ fontSize: 11 }}>{a.vin || '—'}</div>
                </td>
                <td>
                  <div>{a.serviceType}</div>
                  <div className="muted tnum">{a.estimatedMinutes}p (+{a.bufferMinutes}p)</div>
                </td>
                <td className="tnum">{fmtDT(a.preferredAt)}</td>
                <td>
                  <div><strong>{a.bayCode || '—'}</strong></div>
                  <div className="muted">{a.engineer || 'Chưa gán'}</div>
                </td>
                <td>
                  <div className="mono">{a.roNo || '—'}</div>
                  <div className="muted">{a.advisorName || '—'}</div>
                </td>
                <td className="tnum">
                  <div>{fmtMoney(a.estimatedCost)}</div>
                  {a.actualCost != null && <div className="muted">Thực: {fmtMoney(a.actualCost)}</div>}
                </td>
                <td><StatusBadge status={a.status} /></td>
                <td onClick={(e) => e.stopPropagation()}>
                  <div style={{ display: 'flex', flexWrap: 'wrap', gap: 4 }}>
                    <button type="button" className="btn xs ghost" onClick={() => onOpenDetail(a.code)}>Hồ sơ →</button>
                    {a.status === 'Requested' && (
                      <button type="button" className="btn xs info" onClick={() => onOpenAction(a, 'confirm')}>Xác nhận</button>
                    )}
                    {(a.status === 'Confirmed' || a.status === 'Requested') && (
                      <button type="button" className="btn xs" onClick={() => onOpenAction(a, 'checkin')}>Check-in</button>
                    )}
                    {a.status === 'CheckedIn' && (
                      <button type="button" className="btn xs info" onClick={() => onOpenAction(a, 'assign')}>Gán Khoang/KTV</button>
                    )}
                    {a.status === 'AssignedBayAndTech' && (
                      <button type="button" className="btn xs" onClick={() => quickStep(`/api/appointments/${a.code}/start-service`, `Bắt đầu sửa ${a.code}`)}>Bắt đầu sửa</button>
                    )}
                    {a.status === 'InService' && (
                      <button type="button" className="btn xs warning" onClick={() => onOpenAction(a, 'qc')}>QC</button>
                    )}
                    {a.status === 'QualityCheck' && (
                      <button type="button" className="btn xs info" onClick={() => quickStep(`/api/appointments/${a.code}/ready-pickup`, `${a.code} sẵn sàng giao`)}>Sẵn sàng giao</button>
                    )}
                    {['CheckedIn', 'AssignedBayAndTech', 'InService', 'QualityCheck', 'ReadyForPickup'].includes(a.status) && (
                      <button type="button" className="btn xs success" onClick={() => onOpenAction(a, 'done')}>Hoàn tất</button>
                    )}
                    {!['Done', 'Cancelled', 'NoShow', 'Rescheduled'].includes(a.status) && (
                      <>
                        <button type="button" className="btn xs ghost" onClick={() => handleDeposit(a)}>
                          {a.depositStatus === 'Held' ? 'Cấn trừ cọc' : 'Thu cọc'}
                        </button>
                        <button type="button" className="btn xs ghost" onClick={() => onOpenAction(a, 'reschedule')}>Dời</button>
                        <button type="button" className="btn xs danger" onClick={() => onOpenAction(a, 'cancel')}>Hủy</button>
                      </>
                    )}
                    <button
                      type="button"
                      className="btn xs ghost"
                      onClick={() => downloadExport(`/api/v1/export/bookings/${a.code}/slip.pdf`, `phieu-hen-${a.code}.pdf`).catch((e) => onToast(false, e.message))}
                    >
                      PDF
                    </button>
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

      <SlaAutomationDrawer
        open={slaOpen}
        onClose={() => setSlaOpen(false)}
        onToast={onToast}
        onOpenDetail={onOpenDetail}
      />

      <DuplicateMergeModal
        open={dupOpen}
        onClose={() => setDupOpen(false)}
        onToast={onToast}
        onMergedSuccess={() => {
          setDupRefreshTick((t) => t + 1);
          load();
        }}
      />
    </div>
  );
}
