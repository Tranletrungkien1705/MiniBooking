import React, { useEffect, useMemo, useState } from 'react';
import { NavLink, Route, Routes, useLocation, useNavigate } from 'react-router-dom';
import { downloadExport, fetchSession, loginSso, logoutSso, setAuthRequiredHandler } from './api';
import { AppointmentActionModal, AppointmentDetailDrawer, NewBookingModal } from './components/BookingModals';
import { Icon, Modal } from './components/UiKit';
import { submitVinaConsent, VinaConsentCheckbox, VinaCopilotDrawer } from './vinacore-ui';
import AppointmentsPage from './pages/AppointmentsPage';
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

const TIER_1 = '1. Tiếp nhận & Kiểm tra Slot (B1–B2)';
const TIER_2 = '2. Xác nhận, Gantt & No-Show (B3–B5)';
const TIER_3 = '3. Recall, Mở RO & Hiệu suất (B6–B7)';
const TIER_4 = '4. Danh mục Master Data (12)';

const NAV_GROUPS = [
  {
    group: TIER_1,
    items: [
      { to: '/', label: 'Bảng điều hành Xưởng (7 Bước)', icon: 'dashboard' },
      { to: '/appointments', label: 'B1 · Danh sách Lịch hẹn', icon: 'calendar' },
      { to: '/test-drives', label: 'B1 · Đội xe Lái thử Demo', icon: 'car' },
      { to: '/portal', label: 'B1 · Cổng Đặt lịch KH', icon: 'search' },
      { to: '/dispatch', label: 'B2 · Kiểm tra Slot & Gantt Khoang', icon: 'grid' }
    ]
  },
  {
    group: TIER_2,
    items: [
      { to: '/notifications', label: 'B3 · Nhắc hẹn SMS / Zalo ZNS', icon: 'bell' },
      { to: '/care', label: 'B3 · Nhắc bảo dưỡng & CSKH', icon: 'bell' },
      { to: '/waitlist', label: 'B5 · Trễ hẹn, No-Show & Waitlist', icon: 'clock' }
    ]
  },
  {
    group: TIER_3,
    items: [
      { to: '/recall-booking', label: 'B6 · Kiểm tra Recall & Mở RO', icon: 'shield' },
      { to: '/reports', label: 'B7 · Hiệu suất Khoang & Show-Up%', icon: 'chart' }
    ]
  },
  {
    group: TIER_4,
    items: [
      { to: '/masters/bays', label: 'Khoang dịch vụ & Cầu nâng', icon: 'wrench' },
      { to: '/masters/engineers', label: 'Kỹ thuật viên & Kỹ năng', icon: 'users' },
      { to: '/masters/shifts', label: 'Ca trực Kỹ thuật viên', icon: 'clock' },
      { to: '/masters/services', label: 'Gói Dịch vụ & Định mức', icon: 'layers' },
      { to: '/masters/dealers', label: 'Chi nhánh & Xưởng 3S', icon: 'building' },
      { to: '/masters/care-templates', label: 'Mẫu CSKH (5k/10k/20k)', icon: 'bell' },
      { to: '/masters/advisors', label: 'Cố vấn Dịch vụ (CVDV)', icon: 'users' },
      { to: '/masters/customers', label: 'Khách hàng Dịch vụ', icon: 'users' },
      { to: '/masters/vehicles', label: 'Phương tiện / VIN / Recall', icon: 'car' },
      { to: '/masters/blocks', label: 'Chặn lịch & Bảo trì cầu', icon: 'shield' },
      { to: '/masters/reasons', label: 'Mã Lý do Hủy / Dời', icon: 'layers' },
      { to: '/masters/channels', label: 'Kênh Đặt lịch & SLA', icon: 'grid' }
    ]
  }
];

const TOP_TABS = [
  { to: '/', label: '1. Tiếp nhận & Slot (B1–B2)', match: (p) => ['/', '/appointments', '/test-drives', '/portal', '/dispatch'].includes(p) },
  { to: '/notifications', label: '2. Nhắc hẹn & No-Show (B3–B5)', match: (p) => ['/notifications', '/care', '/waitlist'].includes(p) },
  { to: '/recall-booking', label: '3. Recall, RO & BI (B6–B7)', match: (p) => ['/recall-booking', '/reports'].includes(p) },
  { to: '/masters/bays', label: '4. Master Data (12)', match: (p) => p.startsWith('/masters/') }
];

function LoginModal({ notice, onClose, onSuccess }) {
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [showPwd, setShowPwd] = useState(false);
  const [consentTier1, setConsentTier1] = useState(true);
  const [consentTier2, setConsentTier2] = useState(true);
  const [consentAttempted, setConsentAttempted] = useState(false);
  const [err, setErr] = useState(notice || '');
  const [busy, setBusy] = useState(false);

  const submit = async (e) => {
    e.preventDefault();
    setConsentAttempted(true);
    if (!consentTier1) {
      setErr('Vui lòng tích đồng ý Mức 1 theo NĐ 13/2023/NĐ-CP trước khi đăng nhập.');
      return;
    }
    setErr('');
    setBusy(true);
    try {
      await loginSso(email.trim(), password);
      submitVinaConsent('', {
        email: email.trim(),
        fullName: email.trim().split('@')[0],
        systemCode: 'MiniBooking',
        consentProfileAndLogin: consentTier1,
        consentPreferencesAndAiHistory: consentTier2
      }).catch(() => {});
      const sess = await fetchSession();
      onSuccess(sess, email.trim());
    } catch (ex) {
      setErr(ex.message || 'Đăng nhập thất bại.');
    } finally {
      setBusy(false);
    }
  };

  return (
    <Modal
      title="Đăng nhập MiniBooking (MiniSSO)"
      onClose={onClose}
      footer={
        <>
          <button type="button" className="btn ghost" onClick={onClose}>Đóng</button>
          <button type="submit" form="ssoLoginForm" className="btn" disabled={busy || !consentTier1}>
            {busy ? 'Đang xác thực...' : 'Đăng nhập'}
          </button>
        </>
      }
    >
      <form id="ssoLoginForm" onSubmit={submit} style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
        <div className="muted">Xác thực tài khoản doanh nghiệp qua hệ thống SSO tập trung</div>
        <div>
          <label>Email tài khoản *</label>
          <input type="email" required autoFocus value={email} onChange={(e) => setEmail(e.target.value)} placeholder="admin@minisso.dev" />
        </div>
        <div>
          <label>Mật khẩu *</label>
          <div className="pwd-wrap">
            <input type={showPwd ? 'text' : 'password'} required value={password} onChange={(e) => setPassword(e.target.value)} placeholder="Nhập mật khẩu..." />
            <button type="button" className="pwd-toggle" onClick={() => setShowPwd(!showPwd)} aria-label="Hiện hoặc ẩn mật khẩu">
              {showPwd ? 'Ẩn' : 'Hiện'}
            </button>
          </div>
        </div>
        <VinaConsentCheckbox
          consentProfileAndLogin={consentTier1}
          consentPreferencesAndAiHistory={consentTier2}
          onChangeTier1={setConsentTier1}
          onChangeTier2={setConsentTier2}
          showError={consentAttempted}
          disabled={busy}
        />
        {err && <div className="flash err"><span>{err}</span></div>}
      </form>
    </Modal>
  );
}

function PrivacyConsentModal({ session, onClose, onToast }) {
  const [fullName, setFullName] = useState(session?.name || '');
  const [email, setEmail] = useState(session?.email || '');
  const [tier1, setTier1] = useState(false);
  const [tier2, setTier2] = useState(false);
  const [attempted, setAttempted] = useState(false);
  const [busy, setBusy] = useState(false);

  const submit = async (e) => {
    e.preventDefault();
    setAttempted(true);
    if (!tier1) return;
    setBusy(true);
    try {
      await submitVinaConsent('', {
        email: email.trim(),
        fullName: fullName.trim(),
        role: session?.roles?.[0] || 'User',
        systemCode: 'MiniBooking',
        consentProfileAndLogin: tier1,
        consentPreferencesAndAiHistory: tier2
      });
      onToast(true, 'Đã lưu xác nhận đồng thuận dữ liệu cá nhân (NĐ 13/2023).');
      onClose();
    } catch (ex) {
      onToast(false, ex.message || 'Không thể lưu đồng thuận.');
    } finally {
      setBusy(false);
    }
  };

  return (
    <Modal
      title="Đồng thuận Dữ liệu Cá nhân (NĐ 13/2023/NĐ-CP)"
      onClose={onClose}
      footer={
        <>
          <button type="button" className="btn ghost" onClick={onClose}>Đóng</button>
          <button type="submit" form="privacyConsentForm" className="btn" disabled={busy || !tier1}>
            {busy ? 'Đang lưu...' : 'Xác nhận Đồng thuận'}
          </button>
        </>
      }
    >
      <form id="privacyConsentForm" onSubmit={submit} style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
        <div className="form-grid">
          <div>
            <label>Họ và tên *</label>
            <input required value={fullName} onChange={(e) => setFullName(e.target.value)} placeholder="Nguyễn Văn An" />
          </div>
          <div>
            <label>Email *</label>
            <input type="email" required value={email} onChange={(e) => setEmail(e.target.value)} placeholder="an.nv@vinacore.vn" />
          </div>
        </div>
        <VinaConsentCheckbox
          consentProfileAndLogin={tier1}
          consentPreferencesAndAiHistory={tier2}
          onChangeTier1={setTier1}
          onChangeTier2={setTier2}
          showError={attempted}
          disabled={busy}
        />
      </form>
    </Modal>
  );
}

export default function App() {
  const location = useLocation();
  const navigate = useNavigate();

  const [session, setSession] = useState({ authenticated: false, checked: false, name: null, email: null, roles: [] });
  const [collapsed, setCollapsed] = useState(false);
  const [mobileNavOpen, setMobileNavOpen] = useState(false);
  const [navFilter, setNavFilter] = useState('');
  const [masterExpanded, setMasterExpanded] = useState(false);
  const [toasts, setToasts] = useState([]);
  const [loginModal, setLoginModal] = useState({ open: false, notice: '' });
  const [privacyOpen, setPrivacyOpen] = useState(false);

  const [newBookingPrefill, setNewBookingPrefill] = useState(null);
  const [detailCode, setDetailCode] = useState(null);
  const [actionCtx, setActionCtx] = useState(null); // { appt, action }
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
      if (e.key === 'Escape') setMobileNavOpen(false);
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, []);

  useEffect(() => {
    setAuthRequiredHandler((msg) => {
      setSession((s) => ({ ...s, authenticated: false }));
      setLoginModal({ open: true, notice: msg });
    });
    fetchSession().then((s) => setSession({ ...s, checked: true }));
  }, []);

  const currentNavItem = useMemo(() => {
    for (const g of NAV_GROUPS) {
      const found = g.items.find((it) => it.to === location.pathname);
      if (found) return { group: g.group, label: found.label };
    }
    return { group: 'MiniBooking', label: 'Điều phối Xưởng' };
  }, [location.pathname]);

  const handleGlobalExport = async (kind) => {
    try {
      if (kind === 'xlsx') {
        await downloadExport('/api/v1/export/bookings.xlsx', `lich-hen-xuong-${new Date().toISOString().slice(0, 10)}.xlsx`);
        pushToast(true, 'Đã tải xuống Excel tổng hợp (.xlsx)');
      } else {
        await downloadExport('/api/v1/export/bookings.pdf', `lich-hen-xuong-${new Date().toISOString().slice(0, 10)}.pdf`);
        pushToast(true, 'Đã tải xuống Báo cáo PDF (.pdf)');
      }
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') pushToast(false, e.message);
    }
  };

  const handleLogout = async () => {
    await logoutSso();
    setSession({ authenticated: false, checked: true, name: null, email: null, roles: [] });
    pushToast(true, 'Đã đăng xuất');
  };

  const isPublicPortal = location.pathname === '/portal';
  const showAuthGate = session.checked && !session.authenticated && !isPublicPortal;

  return (
    <div className="mb-shell">
      {/* Persistent Topbar on EVERY screen */}
      <header className="mb-topbar">
        <div className="mb-brand-wrap">
          <button
            type="button"
            className="vc-hamburger-btn mb-hamburger"
            onClick={() => setMobileNavOpen((v) => !v)}
            aria-label="Mở menu"
            aria-expanded={mobileNavOpen}
          >
            ☰
          </button>
          <div className="mb-brand" onClick={() => navigate('/')}>
            <div className="mb-brand-mark">MB</div>
            <div>
              <div className="mb-brand-name">MiniBooking</div>
              <div className="mb-brand-sub">Điều phối Lịch hẹn &amp; Công suất Xưởng</div>
            </div>
          </div>
        </div>

        <nav className="mb-top-tabs">
          {TOP_TABS.map((t) => (
            <NavLink key={t.to} to={t.to} className={() => `mb-top-tab ${t.match(location.pathname) ? 'active' : ''}`}>
              {t.label}
            </NavLink>
          ))}
        </nav>

        <div className="mb-top-right">
          <button type="button" className="mb-top-btn" onClick={() => handleGlobalExport('xlsx')} title="Xuất toàn bộ dữ liệu lịch hẹn, khoang, KTV ra Excel">
            <Icon name="excel" size={14} /> Xuất Excel (.xlsx)
          </button>
          <button type="button" className="mb-top-btn" onClick={() => handleGlobalExport('pdf')} title="Xuất danh sách lịch hẹn ra PDF tiếng Việt">
            <Icon name="pdf" size={14} /> In / Tải PDF
          </button>
          <button
            type="button"
            className="mb-top-btn primary"
            onClick={() => (session.authenticated ? setNewBookingPrefill({}) : setLoginModal({ open: true, notice: 'Vui lòng đăng nhập để tạo lịch điều phối.' }))}
          >
            <Icon name="plus" size={14} /> Đặt lịch mới
          </button>
          <button
            type="button"
            className="mb-top-btn"
            onClick={() => setPrivacyOpen(true)}
            title="Đồng thuận Dữ liệu Cá nhân NĐ 13/2023"
          >
            NĐ 13/2023
          </button>
          {session.authenticated ? (
            <>
              <button type="button" className="mb-top-btn" onClick={() => pushToast(true, `Tài khoản: ${session.name || session.email}`)}>
                {session.name || session.email || 'Tài khoản'}
              </button>
              <button type="button" className="mb-top-btn" onClick={handleLogout}>Đăng xuất</button>
            </>
          ) : (
            <button type="button" className="mb-top-btn" onClick={() => setLoginModal({ open: true, notice: '' })}>
              Đăng nhập
            </button>
          )}
        </div>
      </header>

      <div className="mb-body">
        {mobileNavOpen && (
          <div
            className="vc-mobile-backdrop mobile-nav-backdrop"
            onClick={() => setMobileNavOpen(false)}
            aria-hidden="true"
          />
        )}
        <aside className={`mb-sidebar ${collapsed ? 'collapsed' : ''} ${mobileNavOpen ? 'mobile-open' : ''}`}>
          <div className="mb-sidebar-head">
            <span className="mb-sidebar-title">Danh mục Nghiệp vụ</span>
            <div style={{ display: 'flex', gap: 4 }}>
              <button type="button" className="mb-collapse-btn mb-desktop-collapse" onClick={() => setCollapsed(!collapsed)} title="Thu gọn / Mở rộng menu">
                {collapsed ? '»' : '«'}
              </button>
              <button type="button" className="mb-collapse-btn mb-mobile-close" onClick={() => setMobileNavOpen(false)} aria-label="Đóng menu">
                ✕
              </button>
            </div>
          </div>
          <div className="mb-sidebar-search">
            <input value={navFilter} onChange={(e) => setNavFilter(e.target.value)} placeholder="Lọc nhanh menu..." />
          </div>
          <div className="mb-subnav">
            {NAV_GROUPS.map((g) => {
              const items = g.items.filter((it) => !navFilter.trim() || it.label.toLowerCase().includes(navFilter.trim().toLowerCase()));
              if (items.length === 0) return null;
              const isTier4 = g.group === TIER_4;
              const isExpanded = !isTier4 || masterExpanded || Boolean(navFilter.trim()) || location.pathname.startsWith('/masters/');
              return (
                <div key={g.group}>
                  {isTier4 ? (
                    <button
                      type="button"
                      className="mb-nav-group"
                      style={{ width: '100%', textAlign: 'left', background: 'none', border: 'none', cursor: 'pointer', display: 'flex', justifyContent: 'space-between', alignItems: 'center', paddingRight: 8 }}
                      onClick={() => setMasterExpanded((v) => !v)}
                    >
                      <span>{g.group}</span>
                      <span>{isExpanded ? '▾' : '▸'}</span>
                    </button>
                  ) : (
                    <div className="mb-nav-group">{g.group}</div>
                  )}
                  {isExpanded && items.map((it) => (
                    <NavLink
                      key={it.to}
                      to={it.to}
                      end={it.to === '/'}
                      onClick={() => setMobileNavOpen(false)}
                      className={({ isActive }) => `mb-sublink ${isActive ? 'active' : ''}`}
                    >
                      <Icon name={it.icon} size={15} />
                      <span>{it.label}</span>
                    </NavLink>
                  ))}
                </div>
              );
            })}
          </div>
          <div className="mb-sidebar-foot">
            <span>React 18 SPA</span>
            <span className="mono">v2.0</span>
          </div>
        </aside>

        <main className="mb-main">
          <div className="mb-subbar">
            <div className="breadcrumb">
              <span>{currentNavItem.group}</span>
              <span>›</span>
              <strong>{currentNavItem.label}</strong>
            </div>
            <div style={{ display: 'flex', gap: 8, alignItems: 'center' }}>
              <button type="button" className="btn xs ghost" onClick={() => navigate('/dispatch')}>Gantt Khoang &amp; KTV</button>
              <button type="button" className="btn xs ghost" onClick={() => navigate('/portal')}>Cổng Khách hàng</button>
            </div>
          </div>

          <div className="content-body">
            {showAuthGate ? (
              <div className="card auth-gate">
                <div className="login-hero-mark">MB</div>
                <h2 style={{ margin: '0 0 8px', fontSize: 18, fontWeight: 800 }}>MiniBooking — Điều phối Lịch hẹn &amp; Công suất Xưởng</h2>
                <p className="muted" style={{ margin: '0 0 18px' }}>
                  Vui lòng đăng nhập tài khoản MiniSSO để truy cập Bảng điều hành Xưởng, Gantt Khoang/KTV, Master Data và Báo cáo BI.
                </p>
                <div style={{ display: 'flex', gap: 10, justifyContent: 'center', flexWrap: 'wrap' }}>
                  <button type="button" className="btn" onClick={() => setLoginModal({ open: true, notice: '' })}>
                    Đăng nhập bằng Email &amp; Mật khẩu
                  </button>
                  <button type="button" className="btn ghost" onClick={() => navigate('/portal')}>
                    Mở Cổng Đặt lịch Khách hàng (Công khai)
                  </button>
                </div>
              </div>
            ) : !session.checked ? (
              <div className="card muted">Đang kiểm tra phiên làm việc...</div>
            ) : (
              <Routes>
                <Route path="/" element={<DashboardPage onOpenNew={(p = {}) => setNewBookingPrefill(p)} onOpenDetail={setDetailCode} onOpenAction={(appt, action) => setActionCtx({ appt, action })} onToast={pushToast} refreshKey={refreshKey} />} />
                <Route path="/appointments" element={<AppointmentsPage onOpenNew={(p = {}) => setNewBookingPrefill(p)} onOpenDetail={setDetailCode} onOpenAction={(appt, action) => setActionCtx({ appt, action })} onToast={pushToast} refreshKey={refreshKey} />} />
                <Route path="/dispatch" element={<DispatchBoardPage onOpenNew={(p = {}) => setNewBookingPrefill(p)} onOpenDetail={setDetailCode} onOpenAction={(appt, action) => setActionCtx({ appt, action })} onToast={pushToast} refreshKey={refreshKey} />} />
                <Route path="/test-drives" element={<TestDrivesPage onToast={pushToast} refreshKey={refreshKey} />} />
                <Route path="/recall-booking" element={<RecallBookingPage onOpenDetail={setDetailCode} onOpenAction={(appt, action) => setActionCtx({ appt, action })} onToast={pushToast} refreshKey={refreshKey} />} />
                <Route path="/waitlist" element={<WaitlistPage onOpenDetail={setDetailCode} onOpenAction={(appt, action) => setActionCtx({ appt, action })} onToast={pushToast} refreshKey={refreshKey} />} />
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

      {/* Toast notifications */}
      <div className="toast-box">
        {toasts.map((t) => (
          <div key={t.id} className={`flash ${t.ok ? 'ok' : 'err'}`}>
            <span>{t.text}</span>
            <button type="button" className="btn xs gray" onClick={() => setToasts((prev) => prev.filter((x) => x.id !== t.id))}>Đóng</button>
          </div>
        ))}
      </div>

      {loginModal.open && (
        <LoginModal
          notice={loginModal.notice}
          onClose={() => setLoginModal({ open: false, notice: '' })}
          onSuccess={(sess, email) => {
            setSession({ ...sess, checked: true });
            setLoginModal({ open: false, notice: '' });
            pushToast(true, `Xin chào ${sess.name || email}!`);
            setRefreshKey((k) => k + 1);
          }}
        />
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

      {privacyOpen && (
        <PrivacyConsentModal
          session={session}
          onClose={() => setPrivacyOpen(false)}
          onToast={pushToast}
        />
      )}

      <VinaCopilotDrawer
        botName="BookingCopilot"
        providerLabel="Gemini 3.5 Flash"
        roleLabel={session.roles?.length ? session.roles.join(', ') : 'Tổng đài · Lễ tân xưởng · Sales'}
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
