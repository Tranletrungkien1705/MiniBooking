const API_KEY_STORAGE = 'minibooking_apikey';

let onAuthRequiredHandler = null;
export function setAuthRequiredHandler(fn) {
  onAuthRequiredHandler = fn;
}

export function getApiKey() {
  return localStorage.getItem(API_KEY_STORAGE) || 'demo-booking';
}

export async function fetchSession() {
  try {
    const r = await fetch('/api/auth/session', { credentials: 'same-origin' });
    if (r.ok) return await r.json();
  } catch (err) {
    console.warn('[MiniBooking] fetchSession failed:', err?.message || err);
  }
  return { authenticated: false, name: null, email: null, roles: [] };
}

export async function logoutSso() {
  try {
    const r = await fetch('/api/auth/logout', { method: 'POST', credentials: 'same-origin' });
    if (r.ok) return await r.json();
  } catch (err) {
    console.warn('[MiniBooking] logoutSso failed:', err?.message || err);
  }
  return { ok: true };
}

export async function api(path, opts = {}) {
  const headers = { 'X-Api-Key': getApiKey() };
  if (opts.body !== undefined) headers['Content-Type'] = 'application/json';
  const res = await fetch(path, {
    method: opts.method || 'GET',
    ...(opts.cache === 'no-store' ? { cache: 'no-store' } : {}),
    ...(opts.noReplay === true ? { _vcRefreshRetried: true, redirect: 'error' } : {}),
    // Optional abort only for the exact existing anonymous verification read; all other callers unchanged.
    ...(opts.signal && opts.public === true && opts.cache === 'no-store' && opts.noReplay === true &&
      (opts.method == null || opts.method === 'GET') && opts.body === undefined &&
      /^\/api\/book\/[^/?#]+\?phoneLast4=[0-9]{4}$/.test(path) ? { signal: opts.signal } : {}),
    credentials: 'same-origin',
    headers,
    body: opts.body !== undefined ? JSON.stringify(opts.body) : undefined
  });

  if (res.status === 401 && !opts.public) {
    if (onAuthRequiredHandler) onAuthRequiredHandler('Phiên làm việc đã hết hạn. Vui lòng đăng nhập lại.');
    const error = new Error('AUTH_REQUIRED');
    if (opts.noReplay === true) error.httpStatus = 401;
    throw error;
  }

  const text = await res.text();
  let data = null;
  try { data = text ? JSON.parse(text) : null; } catch { data = { raw: text }; }
  if (!res.ok) {
    const error = new Error(data?.error || data?.message || `Lỗi HTTP ${res.status}`);
    if (opts.noReplay === true) error.httpStatus = res.status;
    throw error;
  }
  return data;
}

export async function downloadExport(url, fallbackName, opts = {}) {
  const headers = { 'X-Api-Key': getApiKey() };
  if (opts.body !== undefined) headers['Content-Type'] = 'application/json';
  const res = await fetch(url, {
    method: opts.method || 'GET',
    credentials: 'same-origin',
    headers,
    body: opts.body !== undefined ? JSON.stringify(opts.body) : undefined
  });

  if (res.status === 401) {
    if (onAuthRequiredHandler) onAuthRequiredHandler('Vui lòng đăng nhập để xuất tệp Excel / PDF.');
    throw new Error('AUTH_REQUIRED');
  }

  if (!res.ok) {
    const errTxt = await res.text();
    let msg = `Xuất tệp thất bại (HTTP ${res.status})`;
    try {
      const j = JSON.parse(errTxt);
      if (j?.error) msg = j.error;
    } catch (err) {
      console.warn('[MiniBooking] parse export error response failed:', err?.message || err);
    }
    throw new Error(msg);
  }

  const blob = await res.blob();
  const blobUrl = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = blobUrl;
  a.download = fallbackName;
  document.body.appendChild(a);
  a.click();
  a.remove();
  setTimeout(() => URL.revokeObjectURL(blobUrl), 2500);
}

export function slugifyVietnamese(input) {
  return String(input || 'bao-cao')
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .replace(/đ/g, 'd')
    .replace(/Đ/g, 'D')
    .toLowerCase()
    .replace(/[^a-z0-9]+/g, '-')
    .replace(/^-+|-+$/g, '') || 'bao-cao';
}

export async function exportTable(kind, title, columns, rows, fileNameBase) {
  const url = kind === 'xlsx' ? '/api/v1/export/table.xlsx' : '/api/v1/export/table.pdf';
  const file = `${slugifyVietnamese(fileNameBase || title)}.${kind}`;
  await downloadExport(url, file, {
    method: 'POST',
    body: { title, columns, rows }
  });
}

export const APPT_STATUS_META = {
  Requested: { label: 'Đã đặt (Booked)', tone: 'warning' },
  Confirmed: { label: 'Đã xác nhận (SMS/ZNS)', tone: 'info' },
  CheckedIn: { label: 'Đã Check-in (RO)', tone: 'primary' },
  AssignedBayAndTech: { label: 'Đã gán Khoang & KTV', tone: 'purple' },
  InService: { label: 'Đang sửa chữa', tone: 'info' },
  QualityCheck: { label: 'Kiểm tra QC', tone: 'warning' },
  ReadyForPickup: { label: 'Sẵn sàng giao xe', tone: 'primary' },
  Done: { label: 'Hoàn tất (Completed)', tone: 'success' },
  Waitlisted: { label: 'Hàng chờ (Waitlist)', tone: 'secondary' },
  Rescheduled: { label: 'Đã dời lịch', tone: 'secondary' },
  Cancelled: { label: 'Đã hủy', tone: 'danger' },
  NoShow: { label: 'Không đến (No-Show)', tone: 'danger' },
  // CareReminder statuses
  Scheduled: { label: 'Đã lên lịch', tone: 'secondary' },
  Pending: { label: 'Chờ liên hệ', tone: 'warning' },
  Due: { label: 'Đến hạn nhắc', tone: 'warning' },
  Contacted: { label: 'Đã liên hệ', tone: 'info' },
  Promised: { label: 'Đã hẹn ngày', tone: 'purple' },
  Booked: { label: 'Đã đặt lịch', tone: 'success' },
  Closed: { label: 'Đã đóng', tone: 'secondary' },
  Waiting: { label: 'Đang chờ slot', tone: 'warning' },
  Offered: { label: 'Đã mời nhận slot', tone: 'info' },
  Converted: { label: 'Đã chuyển lịch hẹn', tone: 'success' }
};

export const fmtMoney = (n) => `${Number(n || 0).toLocaleString('vi-VN')} đ`;
export const fmtDate = (s) => s ? new Date(s).toLocaleDateString('vi-VN') : '—';
export const fmtDT = (s) => s ? new Date(s).toLocaleString('vi-VN', { dateStyle: 'short', timeStyle: 'short' }) : '—';
export const fmtTime = (s) => s ? new Date(s).toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' }) : '—';
