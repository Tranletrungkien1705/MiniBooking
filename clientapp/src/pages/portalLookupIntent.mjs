// Only the interactive public status lookup; no write or booking logic.
export const PUBLIC_LOOKUP_DENIED = 'Không thể xác minh mã lịch hẹn và 4 số cuối điện thoại.';

export function publicLookupIntent(code, phoneLast4) {
  if (typeof code !== 'string' || typeof phoneLast4 !== 'string' || phoneLast4.length !== 4 || !/^[0-9]{4}$/.test(phoneLast4)) return null;
  // Match the native visible-ASCII contract exactly, including ASCII-only edge spaces.
  const trimmed = code.replace(/^ +| +$/g, '');
  if (!trimmed || /[^\x21-\x7E]/.test(trimmed)) return null;
  return { code: trimmed.toUpperCase(), phoneLast4 };
}

export function acceptsPublicLookup(intent, response) {
  return Boolean(intent && response && typeof response === 'object' && !Array.isArray(response) &&
    response.verified === true && typeof response.code === 'string' &&
    response.code === intent.code &&
    typeof response.phoneMasked === 'string' && /^\**[0-9]{4}$/.test(response.phoneMasked) && response.phoneMasked.endsWith(intent.phoneLast4));
}

// A→B→A and duplicate submits never reuse an earlier request's ownership.
export function createPublicLookupOwner() {
  let epoch = 0;
  return {
    invalidate() { epoch += 1; },
    begin() { return ++epoch; },
    isCurrent(ticket) { return ticket === epoch; },
  };
}


// Presentation of the exact native ApptStatus enum (Models/Entities.cs).
// StatusAsync returns a current value, not a step history or a capacity receipt.
const PUBLIC_CURRENT_STATUS = Object.freeze({
  Requested: { label: 'Đã nhận yêu cầu', tone: 'pending' },
  Confirmed: { label: 'Xưởng đã xác nhận', tone: 'active' },
  CheckedIn: { label: 'Đã tiếp nhận xe', tone: 'active' },
  AssignedBayAndTech: { label: 'Đã phân công khoang và kỹ thuật viên', tone: 'active' },
  InService: { label: 'Đang sửa chữa', tone: 'active' },
  QualityCheck: { label: 'Kiểm tra chất lượng', tone: 'active' },
  ReadyForPickup: { label: 'Sẵn sàng giao xe', tone: 'active' },
  Done: { label: 'Đã hoàn tất', tone: 'complete' },
  Cancelled: { label: 'Đã hủy', tone: 'stop' },
  NoShow: { label: 'Không đến theo lịch', tone: 'stop' },
  Waitlisted: { label: 'Đang trong hàng chờ', tone: 'pending' },
  Rescheduled: { label: 'Đã đổi lịch', tone: 'neutral' },
});
const UNKNOWN_PUBLIC_STATUS = { label: 'Chưa xác định trạng thái', tone: 'neutral' };

// Preserve the native .NET DateTime's recorded calendar/time and explicit offset.
// A DateTime without an offset does not authorize guessing a device or workshop zone.
export function recordedPublicLookupTime(value) {
  if (typeof value !== 'string') return null;
  const match = /^(\d{4})-(\d{2})-(\d{2})T(\d{2}):(\d{2}):(\d{2})(\.\d{1,7})?(Z|[+-]\d{2}:\d{2})?$/.exec(value);
  if (!match) return null;
  const [, y, m, d, hh, mm, ss, fraction = '', zone = ''] = match;
  const year = Number(y), month = Number(m), day = Number(d);
  const leap = year % 4 === 0 && (year % 100 !== 0 || year % 400 === 0);
  const monthDays = [31, leap ? 29 : 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31];
  if (year < 1 || month < 1 || month > 12 || day < 1 || day > monthDays[month - 1] ||
      Number(hh) > 23 || Number(mm) > 59 || Number(ss) > 59) return null;
  if (zone && zone !== 'Z' && (Number(zone.slice(1, 3)) > 14 || Number(zone.slice(4)) > 59 ||
      (zone.slice(1, 3) === '14' && zone.slice(4) !== '00'))) return null;
  return { raw: value, date: d + '/' + m + '/' + y, time: hh + ':' + mm + ':' + ss + fraction, zone: zone === 'Z' ? 'UTC' : zone };
}

// Fail closed on malformed displayed fields; never expose raw unknown status or
// other untouched response fields. The native proof above remains mandatory.
export function publicLookupSnapshot(intent, response) {
  if (!acceptsPublicLookup(intent, response) ||
      typeof response.customerName !== 'string' || typeof response.serviceType !== 'string' ||
      typeof response.status !== 'string' ||
      !['plate', 'bayCode', 'engineer', 'roNo'].every(k => response[k] == null || typeof response[k] === 'string')) return null;
  const recorded = recordedPublicLookupTime(response.preferredAt);
  if (!recorded) return null;
  const known = Object.hasOwn(PUBLIC_CURRENT_STATUS, response.status);
  const status = known ? PUBLIC_CURRENT_STATUS[response.status] : UNKNOWN_PUBLIC_STATUS;
  return {
    verified: true, code: response.code, customerName: response.customerName, phoneMasked: response.phoneMasked,
    plate: response.plate ?? '', serviceType: response.serviceType, recorded,
    bayCode: response.bayCode ?? '', engineer: response.engineer ?? '', roNo: response.roNo ?? '',
    statusLabel: status.label, statusTone: status.tone, statusKnown: known,
    pendingRequest: response.status === 'Requested',
  };
}
