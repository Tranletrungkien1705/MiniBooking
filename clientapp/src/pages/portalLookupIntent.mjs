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
