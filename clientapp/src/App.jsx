import React, { useEffect, useMemo, useState } from 'react';
import { NavLink, Route, Routes, useLocation, useNavigate } from 'react-router-dom';
import { fetchSession, logoutSso, setAuthRequiredHandler } from './api';
import { AppointmentActionModal, AppointmentDetailDrawer, NewBookingModal } from './components/BookingModals';
import { Icon, Modal } from './components/UiKit';
import {
  useVinaPageExportContext,
  VinaAppSwitcherButton,
  VinaCopilotDrawer,
  VinaLanguageSwitcher,
  VinaNotifBell,
  VinaPageExportProvider,
  VinaRowDetailHost
} from './vinacore-ui';
import AppointmentsPage from './pages/AppointmentsPage';
import AppointmentDetailPage from './pages/AppointmentDetailPage';
import BiReportsPage from './pages/BiReportsPage';
import CareRemindersPage from './pages/CareRemindersPage';
import DashboardPage from './pages/DashboardPage';
import DispatchBoardPage from './pages/DispatchBoardPage';
import MastersPage from './pages/MastersPage';
import PortalPage from './pages/PortalPage';
import WaitlistPage from './pages/WaitlistPage';
import TestDrivesPage from './pages/TestDrivesPage';
import RecallBookingPage from './pages/RecallBookingPage';
import NotificationsQueuePage from './pages/NotificationsQueuePage';

const TIER_1 = 'Tiếp nhận lịch hẹn';
const TIER_2 = 'Nhắc hẹn & Theo dõi khách';
const TIER_3 = 'Triệu hồi & Báo cáo';
const TIER_4 = 'Danh mục dữ liệu';

const NAV_GROUPS = [
  {
    group: TIER_1,
    icon: 'calendar',
    items: [
      { to: '/', label: 'Tổng quan Xưởng', icon: 'dashboard' },
      { to: '/appointments', label: 'Danh sách Lịch hẹn', icon: 'calendar' },
      { to: '/test-drives', label: 'Xe Lái thử', icon: 'car' },
      { to: '/portal', label: 'Cổng Đặt lịch Khách hàng', icon: 'search' },
      { to: '/dispatch', label: 'Lịch Khoang & Kỹ thuật viên', icon: 'grid' }
    ]
  },
  {
    group: TIER_2,
    icon: 'bell',
    items: [
      { to: '/notifications', label: 'Nhắc hẹn qua SMS / Zalo', icon: 'bell' },
      { to: '/care', label: 'Nhắc bảo dưỡng & Chăm sóc KH', icon: 'bell' },
      { to: '/waitlist', label: 'Khách trễ, vắng & Hàng chờ', icon: 'clock' }
    ]
  },
  {
    group: TIER_3,
    icon: 'chart',
    items: [
      { to: '/recall-booking', label: 'Kiểm tra Triệu hồi & Mở lệnh sửa chữa', icon: 'shield' },
      { to: '/reports', label: 'Hiệu suất Khoang & Tỷ lệ khách đến', icon: 'chart' }
    ]
  },
  {
    group: TIER_4,
    icon: 'layers',
    items: [
      { to: '/masters/bays', label: 'Khoang dịch vụ & Cầu nâng', icon: 'wrench' },
      { to: '/masters/engineers', label: 'Kỹ thuật viên & Kỹ năng', icon: 'users' },
      { to: '/masters/shifts', label: 'Ca trực Kỹ thuật viên', icon: 'clock' },
      { to: '/masters/services', label: 'Gói Dịch vụ & Định mức', icon: 'layers' },
      { to: '/masters/dealers', label: 'Chi nhánh & Xưởng 3S', icon: 'building' },
      { to: '/masters/care-templates', label: 'Mẫu Chăm sóc KH (5k/10k/20k)', icon: 'bell' },
      { to: '/masters/advisors', label: 'Cố vấn Dịch vụ (CVDV)', icon: 'users' },
      { to: '/masters/customers', label: 'Khách hàng Dịch vụ', icon: 'users' },
      { to: '/masters/vehicles', label: 'Phương tiện / VIN / Recall', icon: 'car' },
      { to: '/masters/blocks', label: 'Chặn lịch & Bảo trì cầu', icon: 'shield' },
      { to: '/masters/reasons', label: 'Mã Lý do Hủy / Dời', icon: 'layers' },
      { to: '/masters/channels', label: 'Kênh Đặt lịch & SLA', icon: 'grid' }
    ]
  }
];

function AppInner() {
  const location = useLocation();
  const navigate = useNavigate();
  const { exportConfig } = useVinaPageExportContext();

  const [session, setSession] = useState({ authenticated: false, checked: false, name: null, email: null, tenant: null, roles: [] });
  const [sidebarCollapsed, setSidebarCollapsed] = useState(false);
  const [mobileNavOpen, setMobileNavOpen] = useState(false);
  const [navFilter, setNavFilter] = useState('');
  const [ssoError, setSsoError] = useState('');
  const [openGroups, setOpenGroups] = useState({});
  const [toasts, setToasts] = useState([]);
  const [accountModalOpen, setAccountModalOpen] = useState(false);
  const [exportBusy, setExportBusy] = useState('');

  const [newBookingPrefill, setNewBookingPrefill] = useState(null);
  const [detailCode, setDetailCode] = useState(null);
  const [actionCtx, setActionCtx] = useState(null);
  const [refreshKey, setRefreshKey] = useState(0);

  const pushToast = (ok, text) => {
    const id = Date.now() + Math.random();
    setToasts((prev) => [...prev.slice(-3), { id, ok, text }]);
    setTimeout(() => setToasts((prev) => prev.filter((t) => t.id !== id)), 5000);
  };

  useEffect(() => {
    setMobileNavOpen(false);
  }, [location.pathname]);

  useEffect(() => {
    const onKey = (e) => {
      if (e.key === 'Escape') {
        setMobileNavOpen(false);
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
      .catch(() => setSession((s) => ({ ...s, authenticated: false, checked: true })));
  }, []);

  const currentNavItem = useMemo(() => {
    if (location.pathname === '/appointments/new') {
      return { group: TIER_1, label: 'Đặt lịch hẹn mới' };
    }
    if (location.pathname.startsWith('/appointments/')) {
      const code = decodeURIComponent(location.pathname.slice('/appointments/'.length));
      return { group: TIER_1, label: `Hồ sơ Lịch hẹn ${code}` };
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
      try { sessionStorage.removeItem('vc_sso_retried'); } catch {}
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
          try { sessionStorage.setItem('vc_sso_retried', '1'); } catch {}
          go();
        }, 1200);
        return () => clearTimeout(t);
      }
    } catch {}
  }, [isPublicPortal, session.checked, session.authenticated, session?.ssoLoginUrl, ssoError]);

  const toggleGroup = (name) =>
    setOpenGroups((prev) => ({ ...prev, [name]: !prev[name] }));

  // export only on tabular / report screens that registered handlers
  const EXPORT_ROUTES = ['/appointments', '/test-drives', '/dispatch', '/notifications', '/care', '/waitlist', '/recall-booking', '/reports'];
  const isExportScreen = EXPORT_ROUTES.includes(location.pathname) || location.pathname.startsWith('/masters/') || location.pathname.startsWith('/appointments/');
  const canExcel = isExportScreen && !!exportConfig?.onExportExcel;
  const canPdf = isExportScreen && !!exportConfig?.onExportPdf;

  if (!isPublicPortal && (!session.checked || (!session.authenticated && (!ssoError || ssoRetrying)))) {
    return (
      <div style={{ minHeight: '100dvh', display: 'grid', placeItems: 'center', background: '#0f172a', color: '#e2e8f0', padding: 24, textAlign: 'center' }}>
        <div>Đang đồng bộ phiên đăng nhập tập trung MiniSSO...</div>
      </div>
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
    <div className="vc-shell mb-shell-root">
      <VinaRowDetailHost />
      {mobileNavOpen && (
        <div
          className="vc-mobile-backdrop mobile-nav-backdrop"
          onClick={() => setMobileNavOpen(false)}
          aria-hidden="true"
        />
      )}

      <aside
        className={`mb-sidebar${sidebarCollapsed ? ' collapsed' : ''}${mobileNavOpen ? ' mobile-open' : ''}`}
        aria-label="Điều hướng MiniBooking"
      >
        <div className="mb-sidebar-head">
          <div className="mb-brand" onClick={() => navigate('/')}>
            <div className="mb-brand-mark">MB</div>
            <div style={{ minWidth: 0 }}>
              <div className="mb-brand-name">MiniBooking</div>
              <div className="mb-brand-sub">Điều phối Lịch hẹn &amp; Xưởng</div>
            </div>
          </div>
          <button
            type="button"
            className="mb-collapse-btn mb-mobile-close"
            onClick={() => setMobileNavOpen(false)}
            aria-label="Đóng menu"
          >
            <Icon name="x" size={16} />
          </button>
        </div>

        <div className="mb-sidebar-search">
          <input
            type="text"
            value={navFilter}
            onChange={(e) => setNavFilter(e.target.value)}
            placeholder="Lọc nhanh menu..."
            aria-label="Lọc nhanh menu..."
          />
        </div>

        <nav className="mb-subnav">
          {NAV_GROUPS.map((g) => {
            const q = navFilter.trim().toLowerCase();
            const items = q
              ? g.items.filter((it) => it.label.toLowerCase().includes(q))
              : g.items;
            if (items.length === 0) return null;
            const isExpanded = Boolean(q) || Boolean(openGroups[g.group]);
            return (
              <div key={g.group} className="mb-nav-section">
                <button
                  type="button"
                  className="mb-nav-group-btn"
                  aria-expanded={isExpanded}
                  onClick={() => toggleGroup(g.group)}
                >
                  <span className="mb-nav-group-label">
                    <span className="mb-nav-group-ico" aria-hidden="true"><Icon name={g.icon} size={15} /></span>
                    <span>{g.group}</span>
                  </span>
                  <span className="mb-nav-group-chev" aria-hidden="true">
                    <Icon name={isExpanded ? 'chevron-down' : 'chevron-right'} size={15} />
                  </span>
                </button>
                {isExpanded && items.map((it) => (
                  <NavLink
                    key={it.to}
                    to={it.to}
                    end={it.to === '/'}
                    onClick={() => setMobileNavOpen(false)}
                    className={({ isActive }) => `mb-sublink${isActive ? ' active' : ''}`}
                  >
                    <span className="mb-sublink-ico" aria-hidden="true"><Icon name={it.icon} size={15} /></span>
                    <span>{it.label}</span>
                  </NavLink>
                ))}
              </div>
            );
          })}
        </nav>

        <div className="mb-sidebar-foot">
          <a href={ssoPortalUrl} target="_blank" rel="noreferrer" style={{ color: 'var(--brand)', fontWeight: 600, textDecoration: 'none' }}>
            ← Cổng ứng dụng
          </a>
          <span className="mono">MiniBooking</span>
        </div>
      </aside>

      <div className="vc-main-wrap mb-main-wrap">
        <header className="vc-topbar mb-topbar">
          <div className="vc-topbar-left mb-brand-wrap">
            <button
              type="button"
              className="vc-hamburger-btn mb-hamburger"
              onClick={() => setMobileNavOpen((v) => !v)}
              aria-label="Mở menu"
              aria-expanded={mobileNavOpen}
            >
              <Icon name="menu" size={18} />
            </button>
            <button
              type="button"
              className="vc-sidebar-toggle-btn mb-desktop-collapse"
              onClick={() => setSidebarCollapsed((v) => !v)}
              aria-label={sidebarCollapsed ? 'Mở rộng menu trái' : 'Thu gọn menu trái'}
              title={sidebarCollapsed ? 'Mở rộng menu trái' : 'Thu gọn menu trái'}
            >
              <Icon name={sidebarCollapsed ? 'panel-left-open' : 'panel-left-close'} size={17} />
            </button>
            <VinaAppSwitcherButton />
            <div className="mb-top-context">
              <span className="mb-top-crumb-group">{currentNavItem.group}</span>
              <span className="mb-top-crumb-sep">/</span>
              <strong className="mb-top-crumb-title">{currentNavItem.label}</strong>
            </div>
          </div>

          <div className="vc-topbar-actions mb-top-right">
            <VinaNotifBell />
            <VinaLanguageSwitcher />
            <button
              type="button"
              className="mb-top-btn mb-account-btn"
              onClick={() => (session.authenticated ? setAccountModalOpen(true) : startSsoLogin())}
            >
              {accountLabel}
            </button>
            {session.authenticated && (
              <button type="button" className="mb-top-btn mb-logout-btn" onClick={handleLogout} title="Đăng xuất">
                <Icon name="logout" size={15} />
                <span className="mb-btn-label">Đăng xuất</span>
              </button>
            )}
          </div>
        </header>

        <main className="mb-main">
          <div className="mb-subbar">
            <div className="breadcrumb">
              <span>{currentNavItem.group}</span>
              <span>›</span>
              <strong>{currentNavItem.label}</strong>
            </div>
            <div style={{ display: 'flex', gap: 8, alignItems: 'center' }}>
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
            </div>
          </div>

          <div className="content-body">
            {(
              <Routes>
                <Route path="/" element={<DashboardPage onOpenNew={(p = {}) => navigate('/appointments/new', { state: { prefill: p } })} onOpenDetail={(c) => navigate(`/appointments/${encodeURIComponent(c)}`)} onOpenAction={(appt, action) => setActionCtx({ appt, action })} onToast={pushToast} refreshKey={refreshKey} />} />
                <Route path="/appointments" element={<AppointmentsPage onOpenNew={(p = {}) => navigate('/appointments/new', { state: { prefill: p } })} onOpenDetail={(c) => navigate(`/appointments/${encodeURIComponent(c)}`)} onOpenAction={(appt, action) => setActionCtx({ appt, action })} onToast={pushToast} refreshKey={refreshKey} />} />
                <Route path="/appointments/new" element={<AppointmentDetailPage onOpenAction={(appt, action) => setActionCtx({ appt, action })} onToast={pushToast} refreshKey={refreshKey} onSaved={() => setRefreshKey((k) => k + 1)} />} />
                <Route path="/appointments/:code" element={<AppointmentDetailPage onOpenAction={(appt, action) => setActionCtx({ appt, action })} onToast={pushToast} refreshKey={refreshKey} onSaved={() => setRefreshKey((k) => k + 1)} />} />
                <Route path="/dispatch" element={<DispatchBoardPage onOpenNew={(p = {}) => navigate('/appointments/new', { state: { prefill: p } })} onOpenDetail={(c) => navigate(`/appointments/${encodeURIComponent(c)}`)} onOpenAction={(appt, action) => setActionCtx({ appt, action })} onToast={pushToast} refreshKey={refreshKey} />} />
                <Route path="/test-drives" element={<TestDrivesPage onToast={pushToast} refreshKey={refreshKey} />} />
                <Route path="/recall-booking" element={<RecallBookingPage onOpenDetail={(c) => navigate(`/appointments/${encodeURIComponent(c)}`)} onOpenAction={(appt, action) => setActionCtx({ appt, action })} onToast={pushToast} refreshKey={refreshKey} />} />
                <Route path="/waitlist" element={<WaitlistPage onOpenDetail={(c) => navigate(`/appointments/${encodeURIComponent(c)}`)} onOpenAction={(appt, action) => setActionCtx({ appt, action })} onToast={pushToast} refreshKey={refreshKey} />} />
                <Route path="/care" element={<CareRemindersPage onToast={pushToast} refreshKey={refreshKey} />} />
                <Route path="/notifications" element={<NotificationsQueuePage onToast={pushToast} refreshKey={refreshKey} />} />
                <Route path="/portal" element={<PortalPage onToast={pushToast} />} />
                <Route path="/masters/bays" element={<MastersPage masterKey="bays" onToast={pushToast} refreshKey={refreshKey} />} />
                <Route path="/masters/engineers" element={<MastersPage masterKey="engineers" onToast={pushToast} refreshKey={refreshKey} />} />
                <Route path="/masters/shifts" element={<MastersPage masterKey="shifts" onToast={pushToast} refreshKey={refreshKey} />} />
                <Route path="/masters/services" element={<MastersPage masterKey="services" onToast={pushToast} refreshKey={refreshKey} />} />
                <Route path="/masters/dealers" element={<MastersPage masterKey="dealers" onToast={pushToast} refreshKey={refreshKey} />} />
                <Route path="/masters/care-templates" element={<MastersPage masterKey="care-templates" onToast={pushToast} refreshKey={refreshKey} />} />
                <Route path="/masters/advisors" element={<MastersPage masterKey="advisors" onToast={pushToast} refreshKey={refreshKey} />} />
                <Route path="/masters/customers" element={<MastersPage masterKey="customers" onToast={pushToast} refreshKey={refreshKey} />} />
                <Route path="/masters/vehicles" element={<MastersPage masterKey="vehicles" onToast={pushToast} refreshKey={refreshKey} />} />
                <Route path="/masters/blocks" element={<MastersPage masterKey="blocks" onToast={pushToast} refreshKey={refreshKey} />} />
                <Route path="/masters/reasons" element={<MastersPage masterKey="reasons" onToast={pushToast} refreshKey={refreshKey} />} />
                <Route path="/masters/channels" element={<MastersPage masterKey="channels" onToast={pushToast} refreshKey={refreshKey} />} />
                <Route path="/reports" element={<BiReportsPage onToast={pushToast} refreshKey={refreshKey} />} />
                <Route path="*" element={<DashboardPage onOpenNew={(p = {}) => setNewBookingPrefill(p)} onOpenDetail={setDetailCode} onOpenAction={(appt, action) => setActionCtx({ appt, action })} onToast={pushToast} refreshKey={refreshKey} />} />
              </Routes>
            )}
          </div>
        </main>
      </div>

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
    </div>
  );
}

export default function App() {
  return (
    <VinaPageExportProvider>
      <AppInner />
    </VinaPageExportProvider>
  );
}
