import React, { useCallback, useEffect, useMemo, useState } from 'react';
import { api, exportTable, fmtDT, fmtMoney } from '../api';
import { Modal, PaginationBar } from '../components/UiKit';
import {
  useVinaPageExport,
  VinaAuditDiffDrawer,
  VinaEmptyState,
  VinaFloatingBulkBar,
  VinaKpiStrip,
  VinaListToolbar,
  VinaSavedViewsBar,
  VinaSkeletonTable
} from '../vinacore-ui';

const CASE_STATUS_META = {
  Pending: { label: 'Chờ phục hồi', tone: 'warning' },
  RecoverySent: { label: 'Đã gửi ZNS/SMS', tone: 'info' },
  Rescheduled: { label: 'Đã đặt lại lịch', tone: 'success' },
  Lost: { label: 'Hủy vĩnh viễn', tone: 'danger' }
};

const CASE_TYPE_META = {
  NoShow: { label: 'No-Show', tone: 'danger' },
  LateCancel: { label: 'Hủy sát giờ', tone: 'warning' },
  Cancelled: { label: 'Khách hủy', tone: 'secondary' }
};

const BAY_STATUS_META = {
  Freed: { label: 'Khoang trống sẵn lấp', tone: 'warning' },
  AutoFilled: { label: 'Đã lấp tự động', tone: 'success' },
  Expired: { label: 'Hết khung giờ', tone: 'secondary' }
};

const TIER_META = {
  Recall: { label: 'Recall ưu tiên', tone: 'danger' },
  VIP: { label: 'VIP Kim Cương', tone: 'purple' },
  Gold: { label: 'Khách Vàng', tone: 'warning' },
  Standard: { label: 'Tiêu chuẩn', tone: 'secondary' }
};

const WL_STATUS_META = {
  Waiting: { label: 'Đang chờ khoang', tone: 'warning' },
  Assigned: { label: 'Đã lấp khoang', tone: 'success' },
  Confirmed: { label: 'Đã xác nhận', tone: 'info' },
  Cancelled: { label: 'Đã hủy', tone: 'secondary' }
};

const AUDIT_FIELD_LABELS = {
  recoveryStatus: 'Trạng thái phục hồi',
  recoveryChannel: 'Kênh ZNS / SMS',
  recoveryLink: 'Link đặt lại lịch',
  offerNote: 'Ưu đãi giữ chân',
  recoverySentAt: 'Thời điểm gửi ZNS/SMS',
  bayStatus: 'Trạng thái khoang trống',
  freedBayCode: 'Khoang giải phóng',
  status: 'Trạng thái hàng chờ',
  assignedBayCode: 'Khoang được gán',
  assignedSlotAt: 'Khung giờ gán',
  assignedFromCaseCode: 'Nguồn từ ca No-Show',
  assignedBookingCode: 'Mã lịch hẹn mới',
  assignedWaitlistCode: 'Mã Waitlist lấp khoang',
  priorityScore: 'Điểm ưu tiên'
};

export default function NoShowWaitlistPage({ onToast, refreshKey }) {
  const [mode, setMode] = useState('cases'); // 'cases' | 'waitlist' | 'recoveries'
  const [summary, setSummary] = useState(null);
  const [casesRes, setCasesRes] = useState({ items: [], total: 0, page: 1, pageSize: 15, totalPages: 1 });
  const [waitlistRes, setWaitlistRes] = useState({ items: [], total: 0, page: 1, pageSize: 15, totalPages: 1 });
  const [recoveriesRes, setRecoveriesRes] = useState({ items: [], total: 0, page: 1, pageSize: 15, totalPages: 1 });
  const [loading, setLoading] = useState(true);
  const [busyId, setBusyId] = useState(null);

  // Mark-NoShow Workflow Modal
  const [markModalOpen, setMarkModalOpen] = useState(false);
  const [activeAppts, setActiveAppts] = useState([]);
  const [markForm, setMarkForm] = useState({
    bookingCode: '',
    reason: 'Quá giờ hẹn > 30 phút không liên lạc được',
    channel: 'ZNS+SMS',
    validityHours: 48,
    offerNote: 'Miễn phí kiểm tra 20 hạng mục + ưu tiên cầu nâng khi đặt lại trong 48h'
  });
  const [markResult, setMarkResult] = useState(null);

  // 1-Click Token Reschedule Modal
  const [reschedTarget, setReschedTarget] = useState(null);
  const [reschedForm, setReschedForm] = useState({
    newPreferredAt: (() => {
      const d = new Date(Date.now() + 86400000);
      d.setHours(9, 0, 0, 0);
      return new Date(d.getTime() - d.getTimezoneOffset() * 60000).toISOString().slice(0, 16);
    })(),
    bayCode: '',
    engineer: '',
    advisorName: '',
    note: 'Đặt lại lịch 1-click qua kênh phục hồi Zalo/SMS'
  });

  // Filters
  const [q, setQ] = useState('');
  const [statusFilter, setStatusFilter] = useState('all');
  const [bayFilter, setBayFilter] = useState('all');
  const [tierFilter, setTierFilter] = useState('all');
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(15);

  // Selection for VinaFloatingBulkBar
  const [selectedCaseIds, setSelectedCaseIds] = useState([]);
  const [batchBusy, setBatchBusy] = useState(false);

  // Modals & Audit Diff Drawer
  const [recoverTarget, setRecoverTarget] = useState(null);
  const [recoverForm, setRecoverForm] = useState({
    channel: 'ZNS+SMS',
    rescheduleWindow: '48h',
    offerNote: 'Miễn phí kiểm tra 20 hạng mục + ưu tiên cầu nâng khi đặt lại trong 48h'
  });

  const [autoFillTarget, setAutoFillTarget] = useState(null);
  const [autoFillForm, setAutoFillForm] = useState({ caseId: '', bayCode: '', note: '' });

  const [auditState, setAuditState] = useState({ open: false, title: '', subtitle: '', entries: [] });

  const loadData = useCallback(async () => {
    setLoading(true);
    try {
      const caseParams = new URLSearchParams({ page: String(mode === 'cases' ? page : 1), pageSize: String(pageSize) });
      if (q && mode === 'cases') caseParams.set('q', q);
      if (statusFilter !== 'all' && mode === 'cases') caseParams.set('status', statusFilter);
      if (bayFilter !== 'all' && mode === 'cases') caseParams.set('bayStatus', bayFilter);

      const wlParams = new URLSearchParams({ page: String(mode === 'waitlist' ? page : 1), pageSize: String(pageSize) });
      if (q && mode === 'waitlist') wlParams.set('q', q);
      if (statusFilter !== 'all' && mode === 'waitlist') wlParams.set('status', statusFilter);
      if (tierFilter !== 'all' && mode === 'waitlist') wlParams.set('tier', tierFilter);

      const [sumData, cData, wData, recData] = await Promise.all([
        api('/api/v1/noshow-waitlist/summary'),
        api(`/api/v1/noshow-waitlist/cases?${caseParams.toString()}`),
        api(`/api/v1/noshow-waitlist/waitlist?${wlParams.toString()}`),
        api(`/api/v1/noshow-recoveries?page=${mode === 'recoveries' ? page : 1}&pageSize=${pageSize}`).catch(() => ({ items: [], total: 0, page: 1, pageSize: 15, totalPages: 1 }))
      ]);
      setSummary(sumData);
      setCasesRes(cData);
      setWaitlistRes(wData);
      setRecoveriesRes(recData);
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED' && onToast) onToast(false, err.message);
    } finally {
      setLoading(false);
    }
  }, [mode, page, pageSize, q, statusFilter, bayFilter, tierFilter, onToast]);

  useEffect(() => {
    loadData();
  }, [loadData, refreshKey]);

  const freedCases = useMemo(
    () => (casesRes.items || []).filter((c) => c.bayStatus === 'Freed'),
    [casesRes.items]
  );

  const topWaitingCustomer = useMemo(
    () => (waitlistRes.items || []).find((w) => w.status === 'Waiting') || null,
    [waitlistRes.items]
  );

  const openAuditDrawer = (title, subtitle, entries) => {
    setAuditState({
      open: true,
      title,
      subtitle,
      entries: Array.isArray(entries) ? entries : []
    });
  };

  const handleSendRecovery = async (e) => {
    e.preventDefault();
    if (!recoverTarget) return;
    setBusyId(`rec-${recoverTarget.id}`);
    try {
      const res = await api(`/api/v1/noshow-waitlist/cases/${recoverTarget.id}/send-recovery`, {
        method: 'POST',
        body: recoverForm
      });
      if (onToast) onToast(true, res.message || 'Đã gửi link phục hồi ZNS/SMS.');
      setRecoverTarget(null);
      await loadData();
      if (res.item?.auditTrail?.length) {
        openAuditDrawer(
          `Audit Diff · ${res.item.caseCode}`,
          `${res.item.customerName} (${res.item.plate}) · ${res.channel}`,
          res.item.auditTrail
        );
      }
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED' && onToast) onToast(false, err.message);
    } finally {
      setBusyId(null);
    }
  };

  const handleBatchRecover = async () => {
    if (selectedCaseIds.length === 0) return;
    setBatchBusy(true);
    try {
      const res = await api('/api/v1/noshow-waitlist/cases/batch-recover', {
        method: 'POST',
        body: {
          ids: selectedCaseIds,
          channel: 'ZNS+SMS',
          offerNote: 'Tặng kiểm tra 20 hạng mục + ưu tiên cầu nâng khi đặt lại trong 48h'
        }
      });
      if (onToast) onToast(true, res.message || `Đã gửi phục hồi hàng loạt ${res.recoveredCount} ca.`);
      setSelectedCaseIds([]);
      await loadData();
      if (res.auditEntries?.length) {
        openAuditDrawer(
          `Audit Diff · Phục hồi hàng loạt (${res.recoveredCount} ca)`,
          'Gửi đồng loạt ZNS + SMS kèm link đặt lại lịch',
          res.auditEntries
        );
      }
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED' && onToast) onToast(false, err.message);
    } finally {
      setBatchBusy(false);
    }
  };

  const handleAutoFillBay = async (e) => {
    e.preventDefault();
    if (!autoFillTarget) return;
    setBusyId(`fill-${autoFillTarget.id}`);
    try {
      const payload = {
        caseId: autoFillForm.caseId ? Number(autoFillForm.caseId) : null,
        bayCode: autoFillForm.bayCode || null,
        note: autoFillForm.note || null
      };
      const res = await api(`/api/v1/noshow-waitlist/waitlist/${autoFillTarget.id}/auto-fill-bay`, {
        method: 'POST',
        body: payload
      });
      if (onToast) onToast(true, res.message || `Đã tự động lấp khoang ${res.assignedBayCode}.`);
      setAutoFillTarget(null);
      await loadData();
      if (res.waitlistItem?.auditTrail?.length) {
        openAuditDrawer(
          `Audit Diff · Lấp khoang ${res.assignedBayCode}`,
          `${res.waitlistItem.queueCode} · ${res.waitlistItem.customerName} → ${res.assignedBookingCode}`,
          res.waitlistItem.auditTrail
        );
      }
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED' && onToast) onToast(false, err.message);
    } finally {
      setBusyId(null);
    }
  };

  const quickAutoFillTop = async () => {
    if (!topWaitingCustomer) {
      if (onToast) onToast(false, 'Hiện không có khách hàng đang chờ trong Waitlist.');
      return;
    }
    setAutoFillTarget(topWaitingCustomer);
    const matchingFreed = freedCases.find((c) => c.dealerCode === topWaitingCustomer.dealerCode) || freedCases[0];
    setAutoFillForm({
      caseId: matchingFreed ? String(matchingFreed.id) : '',
      bayCode: matchingFreed ? matchingFreed.freedBayCode : 'KHOANG-01',
      note: `Tự động lấp khoang cho khách ưu tiên #1 (${topWaitingCustomer.customerTier} · điểm ${topWaitingCustomer.priorityScore})`
    });
  };

  const openMarkNoShowModal = async () => {
    setMarkResult(null);
    setMarkModalOpen(true);
    try {
      const res = await api('/api/appointments?page=1&pageSize=50');
      const eligible = (res.items || []).filter((a) => !['Done', 'Cancelled', 'NoShow', 'Rescheduled'].includes(a.status));
      setActiveAppts(eligible);
      if (eligible.length > 0) {
        setMarkForm((f) => ({ ...f, bookingCode: eligible[0].code }));
      }
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED' && onToast) onToast(false, err.message);
    }
  };

  const submitMarkNoShow = async (e) => {
    e.preventDefault();
    if (!markForm.bookingCode) return;
    setBusyId('mark-noshow');
    try {
      const res = await api(`/api/v1/bookings/${encodeURIComponent(markForm.bookingCode)}/mark-noshow`, {
        method: 'POST',
        body: {
          reason: markForm.reason,
          channel: markForm.channel,
          validityHours: Number(markForm.validityHours || 48),
          offerNote: markForm.offerNote
        }
      });
      setMarkResult(res);
      onToast?.(true, `Đã đánh dấu No-Show ${res.appointment.code} · Token ${res.recovery.rescheduleToken} · Mời ${res.waitlistOffers?.length || 0} khách Waitlist.`);
      await loadData();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast?.(false, err.message);
    } finally {
      setBusyId(null);
    }
  };

  const suggestRoundRobinBay = async (dealerCode = 'VN001', preferredAt = null) => {
    try {
      const rr = await api('/api/v1/assignments/round-robin/next', {
        method: 'POST',
        body: { dealerCode, preferredAt, commitCursor: false }
      });
      return rr;
    } catch {
      return null;
    }
  };

  const openTokenReschedule = async (rec) => {
    setReschedTarget(rec);
    const rr = await suggestRoundRobinBay(rec.dealerCode || 'VN001', reschedForm.newPreferredAt);
    setReschedForm((f) => ({
      ...f,
      bayCode: rr?.selectedBayCode || rec.freedBayCode || 'KHOANG-01',
      engineer: rr?.selectedEngineerName || '',
      advisorName: rr?.selectedAdvisorName || ''
    }));
  };

  const submitTokenReschedule = async (e) => {
    e.preventDefault();
    if (!reschedTarget) return;
    setBusyId(`resched-${reschedTarget.rescheduleToken}`);
    try {
      const res = await api(`/api/v1/noshow-recoveries/${encodeURIComponent(reschedTarget.rescheduleToken)}/reschedule`, {
        method: 'POST',
        body: reschedForm
      });
      onToast?.(true, `Đã đặt lại lịch ${res.appointment.code} (${res.appointment.bayCode || 'Chưa gán khoang'}) thành công!`);
      setReschedTarget(null);
      await loadData();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast?.(false, err.message);
    } finally {
      setBusyId(null);
    }
  };

  const toggleCaseCheck = (id) => {
    setSelectedCaseIds((prev) => (prev.includes(id) ? prev.filter((x) => x !== id) : [...prev, id]));
  };

  const allCasesChecked = (casesRes.items || []).length > 0 && (casesRes.items || []).every((c) => selectedCaseIds.includes(c.id));

  const toggleAllCases = () => {
    if (allCasesChecked) setSelectedCaseIds([]);
    else setSelectedCaseIds((casesRes.items || []).map((c) => c.id));
  };

  // Register Excel & PDF exports in top subbar
  useVinaPageExport(
    mode === 'cases'
      ? {
          title: 'Phục hồi Hủy hẹn & No-Show (ZNS/SMS)',
          onExportExcel: () =>
            exportTable(
              'xlsx',
              'Phục hồi Hủy hẹn & No-Show',
              ['Mã ca', 'Mã lịch', 'Khách hàng', 'SĐT', 'Biển số', 'Xưởng', 'Khoang trống', 'Loại', 'Trạng thái phục hồi', 'Trạng thái khoang', 'Doanh thu ước tính'],
              (casesRes.items || []).map((c) => [
                c.caseCode, c.bookingCode, c.customerName, c.phone, c.plate, c.dealerCode, c.freedBayCode,
                CASE_TYPE_META[c.caseType]?.label || c.caseType,
                CASE_STATUS_META[c.recoveryStatus]?.label || c.recoveryStatus,
                BAY_STATUS_META[c.bayStatus]?.label || c.bayStatus,
                fmtMoney(c.estimatedRevenue)
              ]),
              'phuc-hoi-noshow-huy-hen'
            ),
          onExportPdf: () =>
            exportTable(
              'pdf',
              'PHỤC HỒI HỦY HẸN & NO-SHOW (ZNS/SMS)',
              ['Mã ca', 'Khách hàng', 'Biển số', 'Khoang', 'Phục hồi', 'Khoang trống', 'Ước tính'],
              (casesRes.items || []).map((c) => [
                c.caseCode, c.customerName, c.plate, c.freedBayCode,
                CASE_STATUS_META[c.recoveryStatus]?.label || c.recoveryStatus,
                BAY_STATUS_META[c.bayStatus]?.label || c.bayStatus,
                fmtMoney(c.estimatedRevenue)
              ]),
              'phuc-hoi-noshow-huy-hen'
            )
        }
      : {
          title: 'Danh sách chờ Waitlist & Tự động Lấp khoang',
          onExportExcel: () =>
            exportTable(
              'xlsx',
              'Danh sách chờ Waitlist & Lấp khoang tự động',
              ['Mã WL', 'Khách hàng', 'SĐT', 'Biển số', 'Hạng', 'Điểm ưu tiên', 'Dịch vụ', 'Khung giờ', 'Trạng thái', 'Khoang gán', 'Mã lịch mới'],
              (waitlistRes.items || []).map((w) => [
                w.queueCode, w.customerName, w.phone, w.plate,
                TIER_META[w.customerTier]?.label || w.customerTier,
                w.priorityScore, w.serviceName, w.preferredSlot,
                WL_STATUS_META[w.status]?.label || w.status,
                w.assignedBayCode || '—', w.assignedBookingCode || '—'
              ]),
              'waitlist-lap-khoang-tu-dong'
            ),
          onExportPdf: () =>
            exportTable(
              'pdf',
              'DANH SÁCH CHỜ WAITLIST & LẤP KHOANG TỰ ĐỘNG',
              ['Mã WL', 'Khách hàng', 'Biển số', 'Hạng', 'Điểm', 'Trạng thái', 'Khoang gán'],
              (waitlistRes.items || []).map((w) => [
                w.queueCode, w.customerName, w.plate,
                TIER_META[w.customerTier]?.label || w.customerTier,
                String(w.priorityScore),
                WL_STATUS_META[w.status]?.label || w.status,
                w.assignedBayCode || '—'
              ]),
              'waitlist-lap-khoang-tu-dong'
            )
        },
    [mode, casesRes.items, waitlistRes.items]
  );

  const kpiItems = useMemo(() => [
    {
      key: 'pending',
      label: 'Chờ gửi phục hồi ZNS/SMS',
      value: summary?.pendingRecoveryCases ?? 0,
      tone: 'warning',
      delta: `${summary?.totalCases ?? 0} tổng ca`,
      deltaType: 'up',
      subtext: 'No-Show / Hủy sát giờ',
      onClick: () => { setMode('cases'); setStatusFilter('Pending'); setBayFilter('all'); setPage(1); }
    },
    {
      key: 'freed',
      label: 'Khoang trống sẵn lấp',
      value: summary?.freedBaysAvailable ?? 0,
      tone: 'danger',
      delta: `${summary?.autoFilledBays ?? 0} đã lấp`,
      deltaType: 'up',
      subtext: 'Có thể gán Waitlist ngay',
      onClick: () => { setMode('cases'); setStatusFilter('all'); setBayFilter('Freed'); setPage(1); }
    },
    {
      key: 'waiting',
      label: 'Khách Waitlist đang chờ',
      value: summary?.waitingCount ?? 0,
      tone: 'brand',
      delta: `${summary?.vipWaitingCount ?? 0} VIP / Recall`,
      deltaType: 'up',
      subtext: 'Xếp theo điểm ưu tiên',
      onClick: () => { setMode('waitlist'); setStatusFilter('Waiting'); setTierFilter('all'); setPage(1); }
    },
    {
      key: 'revenue',
      label: 'Doanh thu phục hồi & lấp khoang',
      value: fmtMoney(summary?.recoveredRevenue ?? 0),
      tone: 'success',
      delta: `${summary?.bayRecoveryRatePct ?? 0}%`,
      deltaType: 'up',
      subtext: `Rủi ro còn lại: ${fmtMoney(summary?.atRiskRevenue ?? 0)}`
    }
  ], [summary]);

  const currentFilters = useMemo(
    () => ({ mode, statusFilter, bayFilter, tierFilter, q }),
    [mode, statusFilter, bayFilter, tierFilter, q]
  );

  const builtInViews = useMemo(() => [
    { id: 'v_pending', name: 'Chờ phục hồi ZNS', filters: { mode: 'cases', statusFilter: 'Pending', bayFilter: 'all', tierFilter: 'all', q: '' }, count: summary?.pendingRecoveryCases },
    { id: 'v_freed', name: 'Khoang trống cần lấp', filters: { mode: 'cases', statusFilter: 'all', bayFilter: 'Freed', tierFilter: 'all', q: '' }, count: summary?.freedBaysAvailable },
    { id: 'v_vip_wl', name: 'Waitlist VIP / Recall', filters: { mode: 'waitlist', statusFilter: 'Waiting', bayFilter: 'all', tierFilter: 'VIP', q: '' }, count: summary?.vipWaitingCount },
    { id: 'v_assigned', name: 'Đã lấp khoang tự động', filters: { mode: 'waitlist', statusFilter: 'Assigned', bayFilter: 'all', tierFilter: 'all', q: '' }, count: summary?.assignedCount }
  ], [summary]);

  const applySavedView = (filters) => {
    setMode(filters?.mode || 'cases');
    setStatusFilter(filters?.statusFilter || 'all');
    setBayFilter(filters?.bayFilter || 'all');
    setTierFilter(filters?.tierFilter || 'all');
    setQ(filters?.q || '');
    setPage(1);
    setSelectedCaseIds([]);
  };

  const resetAllFilters = () => {
    setStatusFilter('all');
    setBayFilter('all');
    setTierFilter('all');
    setQ('');
    setPage(1);
  };

  const toolbarFilters = mode === 'cases'
    ? [
        { key: 'all', label: 'Tất cả ca', active: statusFilter === 'all' && bayFilter === 'all', onClick: () => { setStatusFilter('all'); setBayFilter('all'); setPage(1); } },
        { key: 'Pending', label: 'Chờ gửi ZNS/SMS', count: summary?.pendingRecoveryCases, active: statusFilter === 'Pending', onClick: () => { setStatusFilter('Pending'); setBayFilter('all'); setPage(1); } },
        { key: 'RecoverySent', label: 'Đã gửi link', count: summary?.recoverySentCases, active: statusFilter === 'RecoverySent', onClick: () => { setStatusFilter('RecoverySent'); setBayFilter('all'); setPage(1); } },
        { key: 'Freed', label: 'Khoang trống', count: summary?.freedBaysAvailable, active: bayFilter === 'Freed', onClick: () => { setStatusFilter('all'); setBayFilter('Freed'); setPage(1); } }
      ]
    : [
        { key: 'all', label: 'Tất cả hàng chờ', active: statusFilter === 'all' && tierFilter === 'all', onClick: () => { setStatusFilter('all'); setTierFilter('all'); setPage(1); } },
        { key: 'Waiting', label: 'Đang chờ', count: summary?.waitingCount, active: statusFilter === 'Waiting' && tierFilter === 'all', onClick: () => { setStatusFilter('Waiting'); setTierFilter('all'); setPage(1); } },
        { key: 'Recall', label: 'Ưu tiên Recall', active: tierFilter === 'Recall', onClick: () => { setTierFilter('Recall'); setStatusFilter('all'); setPage(1); } },
        { key: 'VIP', label: 'VIP Kim Cương', active: tierFilter === 'VIP', onClick: () => { setTierFilter('VIP'); setStatusFilter('all'); setPage(1); } },
        { key: 'Assigned', label: 'Đã lấp khoang', count: summary?.assignedCount, active: statusFilter === 'Assigned', onClick: () => { setStatusFilter('Assigned'); setTierFilter('all'); setPage(1); } }
      ];

  return (
    <div style={{ display: 'grid', gap: 14 }}>
      <VinaKpiStrip items={kpiItems} loading={loading && !summary} />

      <VinaSavedViewsBar
        appCode="MiniBooking"
        screenKey="noshow_waitlist"
        currentFilters={currentFilters}
        defaultViews={builtInViews}
        onApplyView={applySavedView}
        onResetFilters={resetAllFilters}
      />

      <VinaListToolbar
        searchValue={q}
        onSearchChange={(val) => { setQ(val); setPage(1); }}
        searchPlaceholder={mode === 'cases' ? 'Tìm mã ca, khách hàng, biển số, khoang trống...' : 'Tìm mã Waitlist, khách hàng, biển số, dịch vụ...'}
        filters={toolbarFilters}
        viewMode={mode}
        viewModes={[
          { key: 'cases', label: `Hủy hẹn & No-Show (${summary?.totalCases ?? 0})` },
          { key: 'waitlist', label: `Waitlist Lấp khoang (${summary?.totalWaitlist ?? 0})` },
          { key: 'recoveries', label: `Token Phục hồi (${recoveriesRes?.total ?? 0})` }
        ]}
        onViewModeChange={(nextMode) => {
          setMode(nextMode);
          setStatusFilter('all');
          setBayFilter('all');
          setTierFilter('all');
          setPage(1);
          setSelectedCaseIds([]);
        }}
        extra={
          <button type="button" className="btn sm ghost" onClick={openMarkNoShowModal}>
            Đánh dấu No-Show Lịch hẹn
          </button>
        }
        primaryAction={{
          label: 'Lấp khoang Top #1 Waitlist',
          onClick: quickAutoFillTop,
          disabled: !topWaitingCustomer || (summary?.freedBaysAvailable ?? 0) === 0
        }}
      />

      <div className="card" style={{ padding: '10px 14px', display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 10 }}>
        <div>
          <strong>Luồng NoShowWorkflow (3 bước tự động):</strong>{' '}
          <span className="muted">1. Đánh dấu No-Show &amp; phát hành Token → 2. Mời Top Waitlist nhận khoang trống → 3. Gửi link ZNS/SMS đặt lại 1-click</span>
        </div>
        <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
          <button type="button" className="btn xs danger" onClick={openMarkNoShowModal}>+ Đánh dấu No-Show &amp; Phát Token</button>
          <button type="button" className="btn xs ghost" onClick={() => setMode('recoveries')}>Xem Token Phục hồi ({recoveriesRes?.total ?? 0})</button>
        </div>
      </div>

      <div className="card" style={{ padding: 0, overflow: 'hidden' }}>
        {loading ? (
          <div style={{ padding: 16 }}>
            <VinaSkeletonTable rows={6} columns={7} />
          </div>
        ) : mode === 'cases' ? (
          (casesRes.items || []).length === 0 ? (
            <VinaEmptyState
              title="Không có hồ sơ No-Show / Hủy hẹn phù hợp"
              description="Thử đặt lại bộ lọc hoặc chuyển sang danh sách Waitlist để lấp khoang."
              action={{ label: 'Đặt lại bộ lọc', onClick: resetAllFilters }}
            />
          ) : (
            <>
              <div className="table-wrap">
                <table data-no-row-detail="true">
                  <thead>
                    <tr>
                      <th style={{ width: 38 }}>
                        <input
                          type="checkbox"
                          checked={allCasesChecked}
                          onChange={toggleAllCases}
                          aria-label="Chọn tất cả hồ sơ No-Show"
                        />
                      </th>
                      <th>Mã ca / Lịch</th>
                      <th>Khách hàng &amp; Xe</th>
                      <th>Xưởng / Khoang trống</th>
                      <th>Loại &amp; Lý do</th>
                      <th>Phục hồi ZNS/SMS</th>
                      <th>Trạng thái khoang</th>
                      <th style={{ textAlign: 'right' }}>Doanh thu</th>
                      <th style={{ textAlign: 'right' }}>Thao tác</th>
                    </tr>
                  </thead>
                  <tbody>
                    {casesRes.items.map((c) => {
                      const recMeta = CASE_STATUS_META[c.recoveryStatus] || { label: c.recoveryStatus, tone: 'secondary' };
                      const typeMeta = CASE_TYPE_META[c.caseType] || { label: c.caseType, tone: 'secondary' };
                      const bayMeta = BAY_STATUS_META[c.bayStatus] || { label: c.bayStatus, tone: 'secondary' };
                      return (
                        <tr key={c.id}>
                          <td>
                            <input
                              type="checkbox"
                              checked={selectedCaseIds.includes(c.id)}
                              onChange={() => toggleCaseCheck(c.id)}
                              aria-label={`Chọn ${c.caseCode}`}
                            />
                          </td>
                          <td>
                            <div className="mono" style={{ fontWeight: 700 }}>{c.caseCode}</div>
                            <div className="muted" style={{ fontSize: 12 }}>{c.bookingCode} · {fmtDT(c.scheduledAt)}</div>
                          </td>
                          <td>
                            <div style={{ fontWeight: 600 }}>{c.customerName}</div>
                            <div className="muted" style={{ fontSize: 12 }}>{c.phone} · <span className="mono">{c.plate}</span></div>
                            <div className="muted" style={{ fontSize: 11 }}>{c.vehicleModel}</div>
                          </td>
                          <td>
                            <span className="badge primary">{c.dealerCode}</span>{' '}
                            <span className="mono" style={{ fontWeight: 700 }}>{c.freedBayCode}</span>
                            <div className="muted" style={{ fontSize: 11, marginTop: 2 }}>{c.serviceName}</div>
                          </td>
                          <td style={{ maxWidth: 220 }}>
                            <span className={`badge ${typeMeta.tone}`}>{typeMeta.label}</span>
                            <div className="muted" style={{ fontSize: 12, marginTop: 3 }}>{c.reason}</div>
                          </td>
                          <td>
                            <span className={`badge ${recMeta.tone}`}>{recMeta.label}</span>
                            {c.recoveryChannel && (
                              <div className="muted" style={{ fontSize: 11, marginTop: 3 }}>
                                Kênh: <strong>{c.recoveryChannel}</strong>
                              </div>
                            )}
                            {c.recoveryLink && (
                              <div className="mono" style={{ fontSize: 11, color: '#0369a1', wordBreak: 'break-all' }}>
                                {c.recoveryLink}
                              </div>
                            )}
                          </td>
                          <td>
                            <span className={`badge ${bayMeta.tone}`}>{bayMeta.label}</span>
                          </td>
                          <td className="tnum" style={{ textAlign: 'right', fontWeight: 600 }}>
                            {fmtMoney(c.estimatedRevenue)}
                          </td>
                          <td style={{ textAlign: 'right', whiteSpace: 'nowrap' }}>
                            <div style={{ display: 'inline-flex', gap: 6, flexWrap: 'wrap', justifyContent: 'flex-end' }}>
                              <button
                                type="button"
                                className="btn xs"
                                disabled={busyId === `rec-${c.id}`}
                                onClick={() => {
                                  setRecoverTarget(c);
                                  setRecoverForm({
                                    channel: c.recoveryChannel || 'ZNS+SMS',
                                    rescheduleWindow: '48h',
                                    offerNote: c.offerNote || 'Miễn phí kiểm tra 20 hạng mục + ưu tiên cầu nâng khi đặt lại trong 48h'
                                  });
                                }}
                              >
                                {c.recoveryStatus === 'Pending' ? 'Gửi ZNS/SMS' : 'Gửi lại'}
                              </button>
                              <button
                                type="button"
                                className="btn xs ghost"
                                onClick={() => openAuditDrawer(`Audit Diff · ${c.caseCode}`, `${c.customerName} (${c.plate})`, c.auditTrail)}
                              >
                                Diff ({c.auditTrail?.length || 0})
                              </button>
                            </div>
                          </td>
                        </tr>
                      );
                    })}
                  </tbody>
                </table>
              </div>
              <div style={{ padding: '10px 14px' }}>
                <PaginationBar
                  page={casesRes.page}
                  pageSize={casesRes.pageSize}
                  total={casesRes.total}
                  totalPages={casesRes.totalPages}
                  onPageChange={setPage}
                  onPageSizeChange={(ps) => { setPageSize(ps); setPage(1); }}
                />
              </div>
            </>
          )
        ) : mode === 'recoveries' ? (
          (recoveriesRes.items || []).length === 0 ? (
            <VinaEmptyState
              title="Chưa có Token phục hồi No-Show nào"
              description="Nhấn 'Đánh dấu No-Show Lịch hẹn' để phát hành Token đặt lại lịch & tự động mời khách Waitlist."
              action={{ label: 'Đánh dấu No-Show Lịch hẹn', onClick: openMarkNoShowModal }}
            />
          ) : (
            <>
              <div className="table-wrap">
                <table data-no-row-detail="true">
                  <thead>
                    <tr>
                      <th>Mã phục hồi / Lịch</th>
                      <th>Khách hàng &amp; Xe</th>
                      <th>Token &amp; Link ZNS/SMS</th>
                      <th>Khoang nhả / Mời Waitlist</th>
                      <th>Trạng thái</th>
                      <th style={{ textAlign: 'right' }}>Thao tác</th>
                    </tr>
                  </thead>
                  <tbody>
                    {recoveriesRes.items.map((r) => (
                      <tr key={r.id}>
                        <td>
                          <div className="mono" style={{ fontWeight: 700 }}>{r.recoveryCode}</div>
                          <div className="muted" style={{ fontSize: 12 }}>{r.appointmentCode} · {fmtDT(r.scheduledAt)}</div>
                        </td>
                        <td>
                          <div style={{ fontWeight: 600 }}>{r.customerName}</div>
                          <div className="muted mono" style={{ fontSize: 12 }}>{r.phone} · {r.plate || '—'}</div>
                        </td>
                        <td>
                          <div className="mono" style={{ fontWeight: 700, color: '#0369a1' }}>{r.rescheduleToken}</div>
                          <div className="muted" style={{ fontSize: 11, wordBreak: 'break-all' }}>{r.rescheduleLink}</div>
                        </td>
                        <td>
                          <span className="badge primary">{r.dealerCode}</span>{' '}
                          <span className="mono">{r.freedBayCode || '—'}</span>
                          <div className="muted" style={{ fontSize: 11 }}>Đã mời Waitlist: <strong>{r.waitlistOfferedCount}</strong></div>
                        </td>
                        <td>
                          <span className={`badge ${r.status === 'Rescheduled' ? 'success' : 'info'}`}>{r.status}</span>
                        </td>
                        <td style={{ textAlign: 'right', whiteSpace: 'nowrap' }}>
                          {r.status !== 'Rescheduled' ? (
                            <button type="button" className="btn xs" onClick={() => openTokenReschedule(r)}>
                              Đặt lại lịch 1-Click
                            </button>
                          ) : (
                            <span className="muted" style={{ fontSize: 12 }}>Đã khôi phục</span>
                          )}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
              <div style={{ padding: '10px 14px' }}>
                <PaginationBar
                  page={recoveriesRes.page}
                  pageSize={recoveriesRes.pageSize}
                  total={recoveriesRes.total}
                  totalPages={recoveriesRes.totalPages}
                  onPageChange={setPage}
                  onPageSizeChange={(ps) => { setPageSize(ps); setPage(1); }}
                />
              </div>
            </>
          )
        ) : (waitlistRes.items || []).length === 0 ? (
          <VinaEmptyState
            title="Chưa có khách hàng chờ phù hợp"
            description="Thử xóa bộ lọc để xem toàn bộ danh sách ưu tiên Waitlist."
            action={{ label: 'Đặt lại bộ lọc', onClick: resetAllFilters }}
          />
        ) : (
          <>
            <div className="table-wrap">
              <table data-no-row-detail="true">
                <thead>
                  <tr>
                    <th>Mã WL &amp; Ưu tiên</th>
                    <th>Khách hàng &amp; Xe</th>
                    <th>Xưởng &amp; Dịch vụ</th>
                    <th>Khung giờ mong muốn</th>
                    <th>Trạng thái</th>
                    <th>Khoang &amp; Lịch đã gán</th>
                    <th style={{ textAlign: 'right' }}>Ước tính</th>
                    <th style={{ textAlign: 'right' }}>Thao tác</th>
                  </tr>
                </thead>
                <tbody>
                  {waitlistRes.items.map((w) => {
                    const tierMeta = TIER_META[w.customerTier] || { label: w.customerTier, tone: 'secondary' };
                    const stMeta = WL_STATUS_META[w.status] || { label: w.status, tone: 'secondary' };
                    return (
                      <tr key={w.id}>
                        <td>
                          <div className="mono" style={{ fontWeight: 700 }}>{w.queueCode}</div>
                          <div style={{ marginTop: 4, display: 'flex', gap: 6, alignItems: 'center' }}>
                            <span className={`badge ${tierMeta.tone}`}>{tierMeta.label}</span>
                            <span className="mono" style={{ fontSize: 12, fontWeight: 700, color: '#0f172a' }}>
                              {w.priorityScore}đ
                            </span>
                          </div>
                        </td>
                        <td>
                          <div style={{ fontWeight: 600 }}>{w.customerName}</div>
                          <div className="muted" style={{ fontSize: 12 }}>{w.phone} · <span className="mono">{w.plate}</span></div>
                          <div className="muted" style={{ fontSize: 11 }}>{w.vehicleModel}</div>
                        </td>
                        <td>
                          <span className="badge primary">{w.dealerCode}</span>
                          <div style={{ fontSize: 12, marginTop: 3 }}>{w.serviceName}</div>
                          <div className="muted" style={{ fontSize: 11 }}>{w.note}</div>
                        </td>
                        <td className="mono" style={{ fontSize: 12 }}>{w.preferredSlot}</td>
                        <td>
                          <span className={`badge ${stMeta.tone}`}>{stMeta.label}</span>
                        </td>
                        <td>
                          {w.assignedBayCode ? (
                            <>
                              <div className="mono" style={{ fontWeight: 700, color: '#15803d' }}>
                                {w.assignedBayCode} → {w.assignedBookingCode}
                              </div>
                              {w.assignedFromCaseCode && (
                                <div className="muted" style={{ fontSize: 11 }}>
                                  Lấp từ ca: {w.assignedFromCaseCode}
                                </div>
                              )}
                            </>
                          ) : (
                            <span className="muted">Chưa gán</span>
                          )}
                        </td>
                        <td className="tnum" style={{ textAlign: 'right', fontWeight: 600 }}>
                          {fmtMoney(w.estimatedRevenue)}
                        </td>
                        <td style={{ textAlign: 'right', whiteSpace: 'nowrap' }}>
                          <div style={{ display: 'inline-flex', gap: 6 }}>
                            {w.status === 'Waiting' && (
                              <button
                                type="button"
                                className="btn xs"
                                disabled={busyId === `fill-${w.id}`}
                                onClick={() => {
                                  const match = freedCases.find((c) => c.dealerCode === w.dealerCode) || freedCases[0];
                                  setAutoFillTarget(w);
                                  setAutoFillForm({
                                    caseId: match ? String(match.id) : '',
                                    bayCode: match ? match.freedBayCode : 'KHOANG-01',
                                    note: `Tự động lấp khoang cho ${w.customerName} (ưu tiên ${w.priorityScore}đ)`
                                  });
                                }}
                              >
                                Lấp khoang ngay
                              </button>
                            )}
                            <button
                              type="button"
                              className="btn xs ghost"
                              onClick={() => openAuditDrawer(`Audit Diff · ${w.queueCode}`, `${w.customerName} (${w.plate})`, w.auditTrail)}
                            >
                              Diff ({w.auditTrail?.length || 0})
                            </button>
                          </div>
                        </td>
                      </tr>
                    );
                  })}
                </tbody>
              </table>
            </div>
            <div style={{ padding: '10px 14px' }}>
              <PaginationBar
                page={waitlistRes.page}
                pageSize={waitlistRes.pageSize}
                total={waitlistRes.total}
                totalPages={waitlistRes.totalPages}
                onPageChange={setPage}
                onPageSizeChange={(ps) => { setPageSize(ps); setPage(1); }}
              />
            </div>
          </>
        )}
      </div>

      <VinaFloatingBulkBar
        selectedCount={mode === 'cases' ? selectedCaseIds.length : 0}
        totalCount={casesRes.items?.length || 0}
        unitLabel="hồ sơ No-Show"
        onSelectAll={toggleAllCases}
        onClearSelection={() => setSelectedCaseIds([])}
        actions={[
          {
            key: 'batch-recover',
            label: 'Gửi phục hồi ZNS/SMS hàng loạt',
            variant: 'primary',
            loading: batchBusy,
            loadingLabel: 'Đang gửi ZNS/SMS...',
            onClick: handleBatchRecover
          }
        ]}
      />

      {recoverTarget && (
        <Modal
          title={`Gửi phục hồi ZNS/SMS · ${recoverTarget.caseCode}`}
          onClose={() => setRecoverTarget(null)}
          footer={
            <>
              <button type="button" className="btn gray sm" onClick={() => setRecoverTarget(null)}>Hủy</button>
              <button
                type="submit"
                form="recover-case-form"
                className="btn sm"
                disabled={busyId === `rec-${recoverTarget.id}`}
              >
                {busyId === `rec-${recoverTarget.id}` ? 'Đang gửi...' : 'Kích hoạt ZNS/SMS & Link đặt lại'}
              </button>
            </>
          }
        >
          <form id="recover-case-form" onSubmit={handleSendRecovery} style={{ display: 'grid', gap: 12 }}>
            <div className="muted" style={{ fontSize: 13 }}>
              Khách hàng: <strong>{recoverTarget.customerName}</strong> ({recoverTarget.phone}) · Xe <strong>{recoverTarget.plate}</strong>
            </div>
            <label style={{ display: 'grid', gap: 4 }}>
              <span>Kênh gửi tự động</span>
              <select
                value={recoverForm.channel}
                onChange={(e) => setRecoverForm((f) => ({ ...f, channel: e.target.value }))}
              >
                <option value="ZNS+SMS">Zalo ZNS + SMS dự phòng (Khuyên dùng)</option>
                <option value="ZNS">Chỉ Zalo ZNS</option>
                <option value="SMS">Chỉ SMS Brandname</option>
              </select>
            </label>
            <label style={{ display: 'grid', gap: 4 }}>
              <span>Hiệu lực link đặt lại lịch</span>
              <select
                value={recoverForm.rescheduleWindow}
                onChange={(e) => setRecoverForm((f) => ({ ...f, rescheduleWindow: e.target.value }))}
              >
                <option value="24h">24 giờ</option>
                <option value="48h">48 giờ</option>
                <option value="72h">72 giờ</option>
              </select>
            </label>
            <label style={{ display: 'grid', gap: 4 }}>
              <span>Ưu đãi giữ chân đính kèm</span>
              <textarea
                rows={3}
                value={recoverForm.offerNote}
                onChange={(e) => setRecoverForm((f) => ({ ...f, offerNote: e.target.value }))}
              />
            </label>
          </form>
        </Modal>
      )}

      {autoFillTarget && (
        <Modal
          title={`Tự động Lấp khoang (Atomic) · ${autoFillTarget.queueCode}`}
          onClose={() => setAutoFillTarget(null)}
          footer={
            <>
              <button type="button" className="btn gray sm" onClick={() => setAutoFillTarget(null)}>Hủy</button>
              <button
                type="submit"
                form="autofill-bay-form"
                className="btn sm"
                disabled={busyId === `fill-${autoFillTarget.id}`}
              >
                {busyId === `fill-${autoFillTarget.id}` ? 'Đang gán khoang...' : 'Xác nhận lấp khoang ngay'}
              </button>
            </>
          }
        >
          <form id="autofill-bay-form" onSubmit={handleAutoFillBay} style={{ display: 'grid', gap: 12 }}>
            <div className="muted" style={{ fontSize: 13 }}>
              Khách Waitlist: <strong>{autoFillTarget.customerName}</strong> ({autoFillTarget.plate}) ·
              Hạng <strong>{autoFillTarget.customerTier}</strong> · Điểm ưu tiên <strong>{autoFillTarget.priorityScore}</strong>
            </div>
            <label style={{ display: 'grid', gap: 4 }}>
              <span>Chọn khoang vừa trống từ ca No-Show / Hủy hẹn</span>
              <select
                value={autoFillForm.caseId}
                onChange={(e) => {
                  const chosen = freedCases.find((c) => String(c.id) === e.target.value);
                  setAutoFillForm((f) => ({
                    ...f,
                    caseId: e.target.value,
                    bayCode: chosen ? chosen.freedBayCode : f.bayCode
                  }));
                }}
              >
                <option value="">-- Tự động ghép khoang trống phù hợp nhất --</option>
                {freedCases.map((c) => (
                  <option key={c.id} value={c.id}>
                    {c.caseCode} · {c.dealerCode} · {c.freedBayCode} ({fmtDT(c.scheduledAt)})
                  </option>
                ))}
              </select>
            </label>
            <label style={{ display: 'grid', gap: 4 }}>
              <span>Mã khoang gán</span>
              <div style={{ display: 'flex', gap: 6 }}>
                <input
                  type="text"
                  value={autoFillForm.bayCode}
                  onChange={(e) => setAutoFillForm((f) => ({ ...f, bayCode: e.target.value }))}
                  placeholder="VD: KHOANG-01"
                />
                <button
                  type="button"
                  className="btn xs ghost"
                  onClick={async () => {
                    const rr = await suggestRoundRobinBay(autoFillTarget.dealerCode || 'VN001');
                    if (rr?.selectedBayCode) {
                      setAutoFillForm((f) => ({ ...f, bayCode: rr.selectedBayCode }));
                      onToast?.(true, `Round-Robin đề xuất khoang ${rr.selectedBayCode} (${rr.selectedAdvisorName})`);
                    }
                  }}
                >
                  Gợi ý Round-Robin
                </button>
              </div>
            </label>
            <label style={{ display: 'grid', gap: 4 }}>
              <span>Ghi chú điều phối (lưu nhật ký xử lý)</span>
              <textarea
                rows={2}
                value={autoFillForm.note}
                onChange={(e) => setAutoFillForm((f) => ({ ...f, note: e.target.value }))}
              />
            </label>
          </form>
        </Modal>
      )}

      <VinaAuditDiffDrawer
        open={auditState.open}
        onClose={() => setAuditState((s) => ({ ...s, open: false }))}
        title={auditState.title}
        subtitle={auditState.subtitle}
        entries={auditState.entries}
        fieldLabels={AUDIT_FIELD_LABELS}
      />

      {markModalOpen && (
        <Modal
          title="Đánh dấu No-Show Lịch hẹn & Tự động Phục hồi"
          wide
          onClose={() => setMarkModalOpen(false)}
          footer={
            <>
              <button type="button" className="btn gray sm" onClick={() => setMarkModalOpen(false)}>Đóng</button>
              <button type="submit" form="mark-noshow-form" className="btn danger sm" disabled={busyId === 'mark-noshow' || !markForm.bookingCode}>
                {busyId === 'mark-noshow' ? 'Đang xử lý...' : 'Xác nhận No-Show & Phát Token'}
              </button>
            </>
          }
        >
          <form id="mark-noshow-form" onSubmit={submitMarkNoShow} style={{ display: 'grid', gap: 12 }}>
            <div className="form-grid">
              <div>
                <label>Chọn lịch hẹn cần đánh dấu No-Show *</label>
                <select required value={markForm.bookingCode} onChange={(e) => setMarkForm((f) => ({ ...f, bookingCode: e.target.value }))}>
                  {activeAppts.length === 0 && <option value="">-- Không có lịch hẹn mở --</option>}
                  {activeAppts.map((a) => (
                    <option key={a.code} value={a.code}>
                      {a.code} · {a.customerName} ({a.plate || a.phone}) · {fmtDT(a.preferredAt)} [{a.status}]
                    </option>
                  ))}
                </select>
              </div>
              <div>
                <label>Kênh gửi Token phục hồi</label>
                <select value={markForm.channel} onChange={(e) => setMarkForm((f) => ({ ...f, channel: e.target.value }))}>
                  <option value="ZNS+SMS">Zalo ZNS + SMS</option>
                  <option value="ZNS">Chỉ Zalo ZNS</option>
                  <option value="SMS">Chỉ SMS Brandname</option>
                </select>
              </div>
              <div>
                <label>Hiệu lực Token (giờ)</label>
                <input type="number" min="4" max="168" value={markForm.validityHours} onChange={(e) => setMarkForm((f) => ({ ...f, validityHours: e.target.value }))} />
              </div>
              <div>
                <label>Lý do No-Show</label>
                <input value={markForm.reason} onChange={(e) => setMarkForm((f) => ({ ...f, reason: e.target.value }))} />
              </div>
            </div>
            <div>
              <label>Ưu đãi giữ chân gửi kèm</label>
              <textarea rows={2} value={markForm.offerNote} onChange={(e) => setMarkForm((f) => ({ ...f, offerNote: e.target.value }))} />
            </div>

            {markResult && (
              <div className="flash ok" style={{ flexDirection: 'column', alignItems: 'flex-start', gap: 6 }}>
                <div>
                  <strong>Đã kích hoạt No-Show Recovery thành công cho {markResult.appointment?.code}!</strong>
                </div>
                <div style={{ fontSize: 12 }}>
                  Token: <strong className="mono">{markResult.recovery?.rescheduleToken}</strong> ·
                  Link: <span className="mono">{markResult.recovery?.rescheduleLink}</span>
                </div>
                <div style={{ fontSize: 12 }}>
                  Đã tự động gửi lời mời nhận slot tới <strong>{markResult.waitlistOffers?.length || 0}</strong> khách Waitlist và xếp hàng <strong>{markResult.notificationsQueued}</strong> tin nhắn ZNS/SMS.
                </div>
              </div>
            )}
          </form>
        </Modal>
      )}

      {reschedTarget && (
        <Modal
          title={`Đặt lại lịch 1-Click qua Token · ${reschedTarget.appointmentCode}`}
          onClose={() => setReschedTarget(null)}
          footer={
            <>
              <button type="button" className="btn gray sm" onClick={() => setReschedTarget(null)}>Hủy</button>
              <button type="submit" form="token-resched-form" className="btn sm" disabled={busyId === `resched-${reschedTarget.rescheduleToken}`}>
                {busyId === `resched-${reschedTarget.rescheduleToken}` ? 'Đang xếp lịch...' : 'Xác nhận Đặt lại lịch (Confirmed)'}
              </button>
            </>
          }
        >
          <form id="token-resched-form" onSubmit={submitTokenReschedule} style={{ display: 'grid', gap: 12 }}>
            <div className="muted" style={{ fontSize: 13 }}>
              Khách hàng: <strong>{reschedTarget.customerName}</strong> ({reschedTarget.phone}) · Token: <strong className="mono">{reschedTarget.rescheduleToken}</strong>
            </div>
            <label style={{ display: 'grid', gap: 4 }}>
              <span>Thời gian hẹn mới *</span>
              <input
                type="datetime-local"
                required
                value={reschedForm.newPreferredAt}
                onChange={(e) => setReschedForm((f) => ({ ...f, newPreferredAt: e.target.value }))}
              />
            </label>
            <div className="form-grid">
              <label style={{ display: 'grid', gap: 4 }}>
                <span>Khoang (Round-Robin gợi ý)</span>
                <input value={reschedForm.bayCode} onChange={(e) => setReschedForm((f) => ({ ...f, bayCode: e.target.value }))} />
              </label>
              <label style={{ display: 'grid', gap: 4 }}>
                <span>Cố vấn dịch vụ</span>
                <input value={reschedForm.advisorName} onChange={(e) => setReschedForm((f) => ({ ...f, advisorName: e.target.value }))} />
              </label>
            </div>
            <label style={{ display: 'grid', gap: 4 }}>
              <span>Ghi chú khôi phục</span>
              <input value={reschedForm.note} onChange={(e) => setReschedForm((f) => ({ ...f, note: e.target.value }))} />
            </label>
          </form>
        </Modal>
      )}
    </div>
  );
}
