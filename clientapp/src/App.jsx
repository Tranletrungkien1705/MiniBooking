import React, { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { Route, Routes, useLocation, useNavigate } from 'react-router-dom';
import { fetchSession, logoutSso, setAuthRequiredHandler } from './api';
import { AppointmentActionModal, AppointmentDetailDrawer, NewBookingModal } from './components/BookingModals';
import { Icon, Modal } from './components/UiKit';
import { BookingChrome, BookingPending } from './components/bookingMotion.jsx';
import {
  useVinaPageExportContext,
  VinaCopilotDrawer,
  VinaLanguageSwitcher,
  VinaNotifBell,
  VinaPageExportProvider,
  VinaRowDetailHost
} from './vinacore-ui';
import { VinaSkyTopbar } from './vinacore-ui/components/VinaSkyTopbar.jsx';
import AppointmentsPage from './pages/AppointmentsPage';
import AppointmentDetailPage from './pages/AppointmentDetailPage';
import BiReportsPage from './pages/BiReportsPage';
import CareRemindersPage from './pages/CareRemindersPage';
import DashboardPage from './pages/DashboardPage';
import DispatchBoardPage from './pages/DispatchBoardPage';
import DispatchDetailPage from './pages/DispatchDetailPage';
import MastersPage from './pages/MastersPage';
import PortalPage from './pages/PortalPage';
import WaitlistPage from './pages/WaitlistPage';
import WaitlistDetailPage from './pages/WaitlistDetailPage';
import TestDrivesPage from './pages/TestDrivesPage';
import TestDriveDetailPage from './pages/TestDriveDetailPage';
import RecallBookingPage from './pages/RecallBookingPage';
import RecallDetailPage from './pages/RecallDetailPage';
import NotificationsQueuePage from './pages/NotificationsQueuePage';
import NoShowWaitlistPage from './pages/NoShowWaitlistPage';
import RoutingFormsPage from './pages/RoutingFormsPage';

/* Approved MiniSSO CalendarDays glyph (Lucide exact geometry; scaled to chrome).
ISC License

Copyright (c) 2026 Lucide Icons and Contributors

Permission to use, copy, modify, and/or distribute this software for any
purpose with or without fee is hereby granted, provided that the above
copyright notice and this permission notice appear in all copies.

THE SOFTWARE IS PROVIDED "AS IS" AND THE AUTHOR DISCLAIMS ALL WARRANTIES
WITH REGARD TO THIS SOFTWARE INCLUDING ALL IMPLIED WARRANTIES OF
MERCHANTABILITY AND FITNESS. IN NO EVENT SHALL THE AUTHOR BE LIABLE FOR
ANY SPECIAL, DIRECT, INDIRECT, OR CONSEQUENTIAL DAMAGES OR ANY DAMAGES
WHATSOEVER RESULTING FROM LOSS OF USE, DATA OR PROFITS, WHETHER IN AN
ACTION OF CONTRACT, NEGLIGENCE OR OTHER TORTIOUS ACTION, ARISING OUT OF
OR IN CONNECTION WITH THE USE OR PERFORMANCE OF THIS SOFTWARE.
*/
const bookingBrandGlyph = <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.65" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true" focusable="false"><path d="M8 2v3"/><path d="M16 2v3"/><rect x="3" y="3" width="18" height="18" rx="2"/><path d="M3 9h18"/><path d="M8 13h.01"/><path d="M12 13h.01"/><path d="M16 13h.01"/><path d="M8 17h.01"/><path d="M12 17h.01"/><path d="M16 17h.01"/></svg>;

const TIER_1 = 'Tiếp nhận lịch hẹn';
const TIER_2 = 'Nhắc hẹn & Theo dõi';
const TIER_3 = 'Triệu hồi & Báo cáo';
const TIER_4 = 'Danh mục';

const NAV_GROUPS = [
  {
    id: 'booking',
    group: TIER_1,
    items: [
      { to: '/', label: 'Tổng quan Xưởng' },
      { to: '/appointments', label: 'Danh sách Lịch hẹn' },
      { to: '/test-drives', label: 'Xe Lái thử' },
      { to: '/portal', label: 'Cổng Đặt lịch Khách hàng' },
      { to: '/dispatch', label: 'Lịch Khoang & Kỹ thuật viên' },
      { to: '/routing-forms', label: 'Phân luồng & Round-Robin' }
    ]
  },
  {
    id: 'care',
    group: TIER_2,
    items: [
      { to: '/notifications', label: 'Nhắc hẹn qua SMS / Zalo' },
      { to: '/care', label: 'Nhắc bảo dưỡng & Chăm sóc KH' },
      { to: '/waitlist', label: 'Khách trễ, vắng & Hàng chờ' },
      { to: '/noshow-waitlist', label: 'Hủy hẹn & Danh sách chờ' }
    ]
  },
  {
    id: 'recall',
    group: TIER_3,
    items: [
      { to: '/recall-booking', label: 'Kiểm tra Triệu hồi & Mở lệnh sửa chữa' },
      { to: '/reports', label: 'Hiệu suất Khoang & Tỷ lệ khách đến' }
    ]
  },
  {
    id: 'masters',
    group: TIER_4,
    items: [
      { to: '/masters/bays', label: 'Khoang dịch vụ & Cầu nâng' },
      { to: '/masters/engineers', label: 'Kỹ thuật viên & Kỹ năng' },
      { to: '/masters/shifts', label: 'Ca trực Kỹ thuật viên' },
      { to: '/masters/services', label: 'Gói Dịch vụ & Định mức' },
      { to: '/masters/dealers', label: 'Chi nhánh & Xưởng 3S' },
      { to: '/masters/care-templates', label: 'Mẫu Chăm sóc KH (5k/10k/20k)' },
      { to: '/masters/advisors', label: 'Cố vấn Dịch vụ (CVDV)' },
      { to: '/masters/customers', label: 'Khách hàng Dịch vụ' },
      { to: '/masters/vehicles', label: 'Phương tiện / VIN / Recall' },
      { to: '/masters/blocks', label: 'Chặn lịch & Bảo trì cầu' },
      { to: '/masters/reasons', label: 'Mã Lý do Hủy / Dời' },
      { to: '/masters/channels', label: 'Kênh Đặt lịch & SLA' }
    ]
  }
];

function DispatchToolbar({ fold, children }) {
  return fold ? <details className="dr-page-tools"><summary>Xuất và điều hướng</summary>{children}</details> : children;
}

function AppInner() {
  const location = useLocation();
  const navigate = useNavigate();
  const { exportConfig } = useVinaPageExportContext();

  const [session, setSession] = useState({ authenticated: false, checked: false, name: null, email: null, tenant: null, roles: [] });
  const [ssoError, setSsoError] = useState('');
  const [toasts, setToasts] = useState([]);
  const [accountModalOpen, setAccountModalOpen] = useState(false);
  const [assistantRequest, setAssistantRequest] = useState(0);
  const [assistantOpen, setAssistantOpen] = useState(false);
  const assistantLauncherRef = useRef(null);
  const [exportBusy, setExportBusy] = useState('');

  const [newBookingPrefill, setNewBookingPrefill] = useState(null);
  const [detailCode, setDetailCode] = useState(null);
  const [actionCtx, setActionCtx] = useState(null);
  const [refreshKey, setRefreshKey] = useState(0);

  const pushToast = useCallback((ok, text) => {
    const id = Date.now() + Math.random();
    setToasts((prev) => [...prev.slice(-3), { id, ok, text }]);
    setTimeout(() => setToasts((prev) => prev.filter((t) => t.id !== id)), 5000);
  }, []);

  useEffect(() => {
    const onKey = (e) => {
      if (e.key === 'Escape') {
        setAccountModalOpen(false);
      }
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, []);

  useEffect(() => {
    const sp = new URLSearchParams(window.location.search);
    const err = sp.get('sso_error');
    if (err) {
      setSsoError(err);
      sp.delete('sso_error');
      const qs = sp.toString();
      window.history.replaceState({}, '', `${window.location.pathname}${qs ? `?${qs}` : ''}${window.location.hash}`);
    }

    setAuthRequiredHandler((msg) => {
      setSession((s) => ({ ...s, authenticated: false }));
      if (msg) pushToast(false, msg);
    });
    fetchSession()
      .then((s) => setSession({ ...s, checked: true }))
      .catch((err) => {
        console.warn('[MiniBooking] fetchSession failed:', err?.message || err);
        setSession((s) => ({ ...s, authenticated: false, checked: true }));
      });
  }, []);

  const currentNavItem = useMemo(() => {
    if (location.pathname === '/appointments/new') {
      return { group: TIER_1, label: 'Đặt lịch hẹn mới' };
    }
    if (location.pathname.startsWith('/appointments/')) {
      const code = decodeURIComponent(location.pathname.slice('/appointments/'.length));
      return { group: TIER_1, label: `Hồ sơ Lịch hẹn ${code}` };
    }
    if (location.pathname.startsWith('/test-drives/')) {
      const id = decodeURIComponent(location.pathname.slice('/test-drives/'.length));
      return { group: TIER_1, label: `Hồ sơ Lái thử ${id}` };
    }
    if (location.pathname.startsWith('/dispatch/')) {
      const id = decodeURIComponent(location.pathname.slice('/dispatch/'.length));
      return { group: TIER_1, label: `Chi tiết Điều phối ${id}` };
    }
    if (location.pathname.startsWith('/waitlist/')) {
      const id = decodeURIComponent(location.pathname.slice('/waitlist/'.length));
      return { group: TIER_2, label: `Hồ sơ Hàng chờ ${id}` };
    }
    if (location.pathname === '/recalls') {
      return { group: TIER_3, label: 'Kiểm tra Triệu hồi & Mở lệnh sửa chữa' };
    }
    if (location.pathname.startsWith('/recalls/')) {
      const id = decodeURIComponent(location.pathname.slice('/recalls/'.length));
      return { group: TIER_3, label: `Hồ sơ Triệu hồi ${id}` };
    }
    if (location.pathname.startsWith('/recall-booking/')) {
      const id = decodeURIComponent(location.pathname.slice('/recall-booking/'.length));
      return { group: TIER_3, label: `Hồ sơ Triệu hồi ${id}` };
    }
    for (const g of NAV_GROUPS) {
      const found = g.items.find((it) => it.to === location.pathname);
      if (found) return { group: g.group, label: found.label };
    }
    return { group: 'MiniBooking', label: 'Điều phối Xưởng' };
  }, [location.pathname]);

  const ssoAuthority = session.ssoAuthority || '';
  const ssoPortalUrl = session.ssoPortalUrl || (ssoAuthority ? `${ssoAuthority}/portal` : '#');

  const startSsoLogin = () => {
    const base = session.ssoLoginUrl || '/api/auth/sso/login';
    const returnTo = `${window.location.pathname}${window.location.search}${window.location.hash}` || '/';
    window.location.assign(`${base}?returnTo=${encodeURIComponent(returnTo)}`);
  };

  const handleScreenExport = async (kind) => {
    if (exportBusy) return;
    if (!session.authenticated) {
      startSsoLogin();
      return;
    }
    const handler = kind === 'xlsx' ? exportConfig?.onExportExcel : exportConfig?.onExportPdf;
    if (!handler) {
      pushToast(false, `Màn hình "${currentNavItem.label}" đang tải dữ liệu để xuất ${kind.toUpperCase()}. Vui lòng thử lại sau giây lát.`);
      return;
    }
    setExportBusy(kind);
    try {
      await handler();
      pushToast(true, `Đã xuất ${kind === 'xlsx' ? 'Excel (.xlsx)' : 'PDF (.pdf)'}: ${exportConfig?.title || currentNavItem.label}`);
    } catch (e) {
      if (e?.message !== 'AUTH_REQUIRED') pushToast(false, e?.message || 'Xuất tệp thất bại.');
    } finally {
      setExportBusy('');
    }
  };

  const handleLogout = async () => {
    setAccountModalOpen(false);
    const res = await logoutSso();
    if (res?.ssoLogoutUrl) {
      window.location.assign(res.ssoLogoutUrl);
      return;
    }
    setSession((s) => ({ ...s, authenticated: false, checked: true, name: null, email: null, tenant: null, roles: [] }));
    pushToast(true, 'Đã đăng xuất phiên làm việc.');
  };

  const isPublicPortal = location.pathname === '/portal' || location.pathname.startsWith('/public/');
  const accountLabel = session.authenticated
    ? `${session.tenant ? `[${session.tenant}] ` : ''}${session.name || session.email || 'Tài khoản'}`
    : 'Đăng nhập MiniSSO';

  const ssoRetrying = Boolean(
    ssoError &&
      (() => {
        try {
          return sessionStorage.getItem('vc_sso_retried') !== '1';
        } catch {
          return false;
        }
      })()
  );

  useEffect(() => {
    if (session.authenticated) {
      try {
        sessionStorage.removeItem('vc_sso_retried');
      } catch (err) {
        console.warn('[MiniBooking] sessionStorage.removeItem failed:', err?.message || err);
      }
      return;
    }
    if (isPublicPortal || !session.checked) return;
    const base = session?.ssoLoginUrl || '/api/auth/sso/login';
    const go = () =>
      window.location.assign(
        `${base}?returnTo=${encodeURIComponent(window.location.pathname + window.location.search + window.location.hash)}`
      );
    if (!ssoError) {
      go();
      return;
    }
    try {
      if (sessionStorage.getItem('vc_sso_retried') !== '1') {
        const t = setTimeout(() => {
          try {
            sessionStorage.setItem('vc_sso_retried', '1');
          } catch (err) {
            console.warn('[MiniBooking] sessionStorage.setItem failed:', err?.message || err);
          }
          go();
        }, 1200);
        return () => clearTimeout(t);
      }
    } catch (err) {
      console.warn('[MiniBooking] sessionStorage access failed:', err?.message || err);
    }
  }, [isPublicPortal, session.checked, session.authenticated, session?.ssoLoginUrl, ssoError]);

  const topbarGroups = useMemo(() => (
    NAV_GROUPS.map((g) => ({
      id: g.id,
      label: g.group,
      items: g.items.map((it) => ({
        id: it.to,
        label: it.label,
        to: it.to,
        end: it.to === '/'
      }))
    }))
  ), []);

  // export only on tabular / report screens that registered handlers
  const EXPORT_ROUTES = ['/appointments', '/test-drives', '/dispatch', '/routing-forms', '/notifications', '/care', '/waitlist', '/noshow-waitlist', '/recall-booking', '/recalls', '/reports'];
  const isExportScreen =
    EXPORT_ROUTES.includes(location.pathname) ||
    location.pathname.startsWith('/masters/') ||
    location.pathname.startsWith('/appointments/') ||
    location.pathname.startsWith('/test-drives/') ||
    location.pathname.startsWith('/recalls/') ||
    location.pathname.startsWith('/recall-booking/') ||
    location.pathname.startsWith('/dispatch/') ||
    location.pathname.startsWith('/waitlist/');
  const canExcel = isExportScreen && !!exportConfig?.onExportExcel;
  const canPdf = isExportScreen && !!exportConfig?.onExportPdf;

  if (!isPublicPortal && (!session.checked || (!session.authenticated && (!ssoError || ssoRetrying)))) {
    return (
      <BookingPending full scene="session" label="Đang đồng bộ phiên đăng nhập tập trung MiniSSO…" />
    );
  }
  if (!isPublicPortal && !session.authenticated) {
    return (
      <div style={{ minHeight: '100dvh', display: 'grid', placeItems: 'center', background: '#0f172a', padding: 16 }}>
        <div className="card auth-gate">
          <div className="login-hero-mark">MB</div>
          <h2 style={{ margin: '0 0 8px', fontSize: 18, fontWeight: 800 }}>MiniBooking — Xác thực tập trung MiniSSO</h2>
          <p className="muted" style={{ margin: '0 0 18px' }}>{ssoError}</p>
          <div style={{ display: 'flex', gap: 10, justifyContent: 'center', flexWrap: 'wrap' }}>
            <button type="button" className="btn" onClick={startSsoLogin}>Đăng nhập qua MiniSSO</button>
          </div>
        </div>
      </div>
    );
  }

  return (
    <BookingChrome staff={!isPublicPortal} className={location.pathname === '/dispatch' ? "vsky-shell mb-shell-root dr-shell" : "vsky-shell mb-shell-root"}>
      <VinaRowDetailHost />
      <VinaSkyTopbar
        brandName="MiniBooking"
        brandSub=""
        brandMark="MB"
        brandIcon={bookingBrandGlyph}
        onBrandClick={() => navigate('/')}
        groups={topbarGroups}
        activePath={location.pathname}
        onNavigate={(item) => { if (item?.to) navigate(item.to); }}
        showAppSwitcher={true}
        rightSlot={
          <>
            <VinaNotifBell />
            <VinaLanguageSwitcher />
            <button
              type="button"
              className="mb-top-btn mb-account-btn"
              title={accountLabel}
              aria-label={accountLabel}
              onClick={() => (session.authenticated ? setAccountModalOpen(true) : startSsoLogin())}
            >
              <span className="mb-account-label">{accountLabel}</span>
              {!isPublicPortal && <svg className="mb-mobile-account-icon" width="19" height="19" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" aria-hidden="true"><circle cx="12" cy="8" r="3.5"/><path d="M5 20v-2a7 7 0 0 1 14 0v2"/></svg>}
            </button>
            {session.authenticated && (
              <button type="button" className="mb-top-btn mb-logout-btn" onClick={handleLogout} title="Đăng xuất" aria-label="Đăng xuất SSO">
                <Icon name="logout" size={15} />
                <span className="mb-btn-label">Đăng xuất</span>
              </button>
            )}
            {!isPublicPortal && (
              <button type="button" ref={assistantLauncherRef} className="mb-top-btn mb-inline-copilot" aria-label="Mở BookingCopilot" title="Mở BookingCopilot" aria-expanded={assistantOpen} onClick={() => setAssistantRequest((n) => n + 1)}>
                <svg width="19" height="19" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" aria-hidden="true"><path d="M12 2l2.5 7.5L22 12l-7.5 2.5L12 22l-2.5-7.5L2 12l7.5-2.5L12 2Z"/></svg>
              </button>
            )}
          </>
        }
      />

      <main className="vsky-main">
        <div className="mb-subbar">
          <div className="breadcrumb">
            <span>{currentNavItem.group}</span>
            <span>›</span>
            <strong>{currentNavItem.label}</strong>
          </div>
          <DispatchToolbar fold={location.pathname === '/dispatch'}><div style={{ display: 'flex', gap: 8, alignItems: 'center', flexWrap: 'wrap' }}>
            {canExcel && (
              <button type="button" className="btn xs ghost" disabled={!!exportBusy} onClick={() => handleScreenExport('xlsx')} title={`Xuất Excel (.xlsx) · ${exportConfig?.title || currentNavItem.label}`}>
                <Icon name="excel" size={13} /> {exportBusy === 'xlsx' ? 'Đang xuất...' : 'Xuất Excel (.xlsx)'}
              </button>
            )}
            {canPdf && (
              <button type="button" className="btn xs ghost" disabled={!!exportBusy} onClick={() => handleScreenExport('pdf')} title={`In / Tải PDF · ${exportConfig?.title || currentNavItem.label}`}>
                <Icon name="pdf" size={13} /> {exportBusy === 'pdf' ? 'Đang tạo...' : 'In / Tải PDF'}
              </button>
            )}
            <button type="button" className="btn xs ghost" onClick={() => navigate('/dispatch')}>Lịch Khoang &amp; Kỹ thuật viên</button>
            <button type="button" className="btn xs ghost" onClick={() => navigate('/portal')}>Cổng Khách hàng</button>
          </div></DispatchToolbar>
        </div>

        <div className="content-body">
          <Routes>
            <Route path="/" element={<DashboardPage onOpenNew={(p = {}) => navigate('/appointments/new', { state: { prefill: p } })} onOpenDetail={(c) => navigate(`/appointments/${encodeURIComponent(c)}`)} onOpenAction={(appt, action) => setActionCtx({ appt, action })} onToast={pushToast} refreshKey={refreshKey} />} />
            <Route path="/appointments" element={<AppointmentsPage onOpenNew={(p = {}) => navigate('/appointments/new', { state: { prefill: p } })} onOpenDetail={(c) => navigate(`/appointments/${encodeURIComponent(c)}`)} onOpenAction={(appt, action) => setActionCtx({ appt, action })} onToast={pushToast} refreshKey={refreshKey} />} />
            <Route path="/appointments/new" element={<AppointmentDetailPage onOpenAction={(appt, action) => setActionCtx({ appt, action })} onToast={pushToast} refreshKey={refreshKey} onSaved={() => setRefreshKey((k) => k + 1)} />} />
            <Route path="/appointments/:code" element={<AppointmentDetailPage onOpenAction={(appt, action) => setActionCtx({ appt, action })} onToast={pushToast} refreshKey={refreshKey} onSaved={() => setRefreshKey((k) => k + 1)} />} />
            <Route path="/dispatch" element={<DispatchBoardPage onOpenNew={(p = {}) => navigate('/appointments/new', { state: { prefill: p } })} onOpenDetail={(c) => navigate(`/appointments/${encodeURIComponent(c)}`)} onOpenAction={(appt, action) => setActionCtx({ appt, action })} onToast={pushToast} refreshKey={refreshKey} />} />
            <Route path="/dispatch/:id" element={<DispatchDetailPage onOpenNew={(p = {}) => navigate('/appointments/new', { state: { prefill: p } })} onOpenDetail={(c) => navigate(`/appointments/${encodeURIComponent(c)}`)} onToast={pushToast} refreshKey={refreshKey} onSaved={() => setRefreshKey((k) => k + 1)} />} />
            <Route path="/routing-forms" element={<RoutingFormsPage onToast={pushToast} refreshKey={refreshKey} />} />
            <Route path="/test-drives" element={<TestDrivesPage onToast={pushToast} refreshKey={refreshKey} />} />
            <Route path="/test-drives/:id" element={<TestDriveDetailPage onToast={pushToast} refreshKey={refreshKey} onSaved={() => setRefreshKey((k) => k + 1)} />} />
            <Route path="/recall-booking" element={<RecallBookingPage onOpenDetail={(c) => navigate(`/appointments/${encodeURIComponent(c)}`)} onOpenAction={(appt, action) => setActionCtx({ appt, action })} onToast={pushToast} refreshKey={refreshKey} />} />
            <Route path="/recall-booking/:id" element={<RecallDetailPage onOpenDetail={(c) => navigate(`/appointments/${encodeURIComponent(c)}`)} onToast={pushToast} refreshKey={refreshKey} onSaved={() => setRefreshKey((k) => k + 1)} />} />
            <Route path="/recalls" element={<RecallBookingPage onOpenDetail={(c) => navigate(`/appointments/${encodeURIComponent(c)}`)} onOpenAction={(appt, action) => setActionCtx({ appt, action })} onToast={pushToast} refreshKey={refreshKey} />} />
            <Route path="/recalls/:id" element={<RecallDetailPage onOpenDetail={(c) => navigate(`/appointments/${encodeURIComponent(c)}`)} onToast={pushToast} refreshKey={refreshKey} onSaved={() => setRefreshKey((k) => k + 1)} />} />
            <Route path="/waitlist" element={<WaitlistPage onOpenDetail={(c) => navigate(`/appointments/${encodeURIComponent(c)}`)} onOpenAction={(appt, action) => setActionCtx({ appt, action })} onToast={pushToast} refreshKey={refreshKey} />} />
            <Route path="/waitlist/:id" element={<WaitlistDetailPage onOpenDetail={(c) => navigate(`/appointments/${encodeURIComponent(c)}`)} onToast={pushToast} refreshKey={refreshKey} onSaved={() => setRefreshKey((k) => k + 1)} />} />
            <Route path="/noshow-waitlist" element={<NoShowWaitlistPage onToast={pushToast} refreshKey={refreshKey} />} />
            <Route path="/care" element={<CareRemindersPage onToast={pushToast} refreshKey={refreshKey} />} />
            <Route path="/notifications" element={<NotificationsQueuePage onToast={pushToast} refreshKey={refreshKey} />} />
            <Route path="/portal" element={<PortalPage onToast={pushToast} />} />
            <Route path="/masters/bays" element={<MastersPage key="bays" masterKey="bays" onToast={pushToast} refreshKey={refreshKey} />} />
            <Route path="/masters/engineers" element={<MastersPage key="engineers" masterKey="engineers" onToast={pushToast} refreshKey={refreshKey} />} />
            <Route path="/masters/shifts" element={<MastersPage key="shifts" masterKey="shifts" onToast={pushToast} refreshKey={refreshKey} />} />
            <Route path="/masters/services" element={<MastersPage key="services" masterKey="services" onToast={pushToast} refreshKey={refreshKey} />} />
            <Route path="/masters/dealers" element={<MastersPage key="dealers" masterKey="dealers" onToast={pushToast} refreshKey={refreshKey} />} />
            <Route path="/masters/care-templates" element={<MastersPage key="care-templates" masterKey="care-templates" onToast={pushToast} refreshKey={refreshKey} />} />
            <Route path="/masters/advisors" element={<MastersPage key="advisors" masterKey="advisors" onToast={pushToast} refreshKey={refreshKey} />} />
            <Route path="/masters/customers" element={<MastersPage key="customers" masterKey="customers" onToast={pushToast} refreshKey={refreshKey} />} />
            <Route path="/masters/vehicles" element={<MastersPage key="vehicles" masterKey="vehicles" onToast={pushToast} refreshKey={refreshKey} />} />
            <Route path="/masters/blocks" element={<MastersPage key="blocks" masterKey="blocks" onToast={pushToast} refreshKey={refreshKey} />} />
            <Route path="/masters/reasons" element={<MastersPage key="reasons" masterKey="reasons" onToast={pushToast} refreshKey={refreshKey} />} />
            <Route path="/masters/channels" element={<MastersPage key="channels" masterKey="channels" onToast={pushToast} refreshKey={refreshKey} />} />
            <Route path="/reports" element={<BiReportsPage onToast={pushToast} refreshKey={refreshKey} />} />
            <Route path="*" element={<DashboardPage onOpenNew={(p = {}) => setNewBookingPrefill(p)} onOpenDetail={setDetailCode} onOpenAction={(appt, action) => setActionCtx({ appt, action })} onToast={pushToast} refreshKey={refreshKey} />} />
          </Routes>
        </div>
      </main>

      <div className="toast-box">
        {toasts.map((t) => (
          <div key={t.id} className={`flash ${t.ok ? 'ok' : 'err'}`}>
            <span>{t.text}</span>
            <button type="button" className="btn xs gray" onClick={() => setToasts((prev) => prev.filter((x) => x.id !== t.id))}>Đóng</button>
          </div>
        ))}
      </div>

      {accountModalOpen && (
        <Modal
          title="Tài khoản & Tổ chức (MiniSSO Tập trung)"
          onClose={() => setAccountModalOpen(false)}
          footer={
            <>
              <button type="button" className="btn danger sm" onClick={handleLogout}>
                Đăng xuất SSO
              </button>
              <a
                href={ssoPortalUrl}
                target="_blank"
                rel="noreferrer"
                className="btn ghost sm"
              >
                Cổng ứng dụng
              </a>
              <a
                href={`${ssoAuthority}/privacy-consent`}
                target="_blank"
                rel="noreferrer"
                className="btn ghost sm"
              >
                Quản trị tài khoản &amp; NĐ 13
              </a>
              <button type="button" className="btn gray sm" onClick={() => setAccountModalOpen(false)}>
                Đóng
              </button>
            </>
          }
        >
          <div style={{ display: 'grid', gridTemplateColumns: '125px 1fr', gap: 10, fontSize: 13 }}>
            <span className="muted">Tổ chức (Tenant)</span>
            <strong>{session.tenant || 'VinaCore'}</strong>
            <span className="muted">Người dùng</span>
            <span>{session.name || '—'}</span>
            <span className="muted">Email</span>
            <span>{session.email || '—'}</span>
            <span className="muted">Vai trò</span>
            <span className="mono">{(session.roles || []).join(', ') || 'User'}</span>
          </div>
        </Modal>
      )}

      {newBookingPrefill && (
        <NewBookingModal
          prefill={newBookingPrefill}
          onClose={() => setNewBookingPrefill(null)}
          onSaved={() => setRefreshKey((k) => k + 1)}
          onToast={pushToast}
        />
      )}

      {detailCode && (
        <AppointmentDetailDrawer
          code={detailCode}
          onClose={() => setDetailCode(null)}
          onOpenAction={(appt, action) => setActionCtx({ appt, action })}
          onReload={() => setRefreshKey((k) => k + 1)}
          onToast={pushToast}
        />
      )}

      {actionCtx && (
        <AppointmentActionModal
          appt={actionCtx.appt}
          action={actionCtx.action}
          onClose={() => setActionCtx(null)}
          onSaved={() => { setRefreshKey((k) => k + 1); }}
          onToast={pushToast}
        />
      )}

      <VinaCopilotDrawer
        inlinePhoneLauncher={!isPublicPortal ? { requestId: assistantRequest, focusRef: assistantLauncherRef, onOpenChange: setAssistantOpen } : null}
        botName="BookingCopilot"
        providerLabel="Gemini 3.5 Flash"
        roleLabel={session.roles?.length ? session.roles.join(', ') : 'Tổng đài · Lễ tân xưởng · Sales'}
        ssoLoginUrl={session.ssoLoginUrl || '/api/auth/sso/login'}
        suggestedPrompts={[
          'Kiểm tra khoang trống ngày mai tại xưởng VN001',
          'Danh sách hàng đợi No-Show và triệu hồi Recall',
          'Đặt lịch bảo dưỡng 10000km cho khách Trần Minh Tuấn 0903123456 ngày mai 09:00',
          'Đặt lịch lái thử IONIQ 5 cho khách Lê Thu Hà 0988776655 sáng mai'
        ]}
        welcomeMessage="Xin chào! Tôi là BookingCopilot — kiểm tra khoang/slot trống, hàng đợi No-Show/Recall và tạo lịch bảo dưỡng hoặc lái thử (qua Thẻ Xác Nhận)."
        onActionConfirmed={() => setRefreshKey((k) => k + 1)}
      />
    </BookingChrome>
  );
}

export default function App() {
  return (
    <VinaPageExportProvider>
      <AppInner />
    </VinaPageExportProvider>
  );
}
