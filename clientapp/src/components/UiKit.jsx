import React, { useRef } from 'react';
import { APPT_STATUS_META } from '../api';

export function Icon({ name, size = 16 }) {
  const props = { width: size, height: size, viewBox: '0 0 24 24', fill: 'none', stroke: 'currentColor', strokeWidth: 2, strokeLinecap: 'round', strokeLinejoin: 'round' };
  switch (name) {
    case 'dashboard': return <svg {...props}><rect x="3" y="3" width="7" height="9" rx="1.5" /><rect x="14" y="3" width="7" height="5" rx="1.5" /><rect x="14" y="12" width="7" height="9" rx="1.5" /><rect x="3" y="16" width="7" height="5" rx="1.5" /></svg>;
    case 'calendar': return <svg {...props}><rect x="3" y="4" width="18" height="18" rx="2" /><line x1="16" y1="2" x2="16" y2="6" /><line x1="8" y1="2" x2="8" y2="6" /><line x1="3" y1="10" x2="21" y2="10" /></svg>;
    case 'grid': return <svg {...props}><rect x="3" y="3" width="18" height="18" rx="2" /><line x1="3" y1="9" x2="21" y2="9" /><line x1="3" y1="15" x2="21" y2="15" /><line x1="9" y1="3" x2="9" y2="21" /></svg>;
    case 'clock': return <svg {...props}><circle cx="12" cy="12" r="9" /><polyline points="12 7 12 12 15 15" /></svg>;
    case 'wrench': return <svg {...props}><path d="M14.7 6.3a1 1 0 0 0 0 1.4l1.6 1.6a1 1 0 0 0 1.4 0l3.77-3.77a6 6 0 0 1-7.94 7.94l-6.91 6.91a2.12 2.12 0 0 1-3-3l6.91-6.91a6 6 0 0 1 7.94-7.94l-3.76 3.76z" /></svg>;
    case 'users': return <svg {...props}><path d="M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2" /><circle cx="9" cy="7" r="4" /><path d="M22 21v-2a4 4 0 0 0-3-3.87" /><path d="M16 3.13a4 4 0 0 1 0 7.75" /></svg>;
    case 'bell': return <svg {...props}><path d="M18 8A6 6 0 0 0 6 8c0 7-3 9-3 9h18s-3-2-3-9" /><path d="M13.73 21a2 2 0 0 1-3.46 0" /></svg>;
    case 'chart': return <svg {...props}><line x1="18" y1="20" x2="18" y2="10" /><line x1="12" y1="20" x2="12" y2="4" /><line x1="6" y1="20" x2="6" y2="14" /></svg>;
    case 'layers': return <svg {...props}><polygon points="12 2 2 7 12 12 22 7 12 2" /><polyline points="2 17 12 22 22 17" /><polyline points="2 12 12 17 22 12" /></svg>;
    case 'building': return <svg {...props}><path d="M6 22V4a2 2 0 0 1 2-2h8a2 2 0 0 1 2 2v18Z" /><path d="M6 12H4a2 2 0 0 0-2 2v6a2 2 0 0 0 2 2h2" /><path d="M18 9h2a2 2 0 0 1 2 2v9a2 2 0 0 1-2 2h-2" /></svg>;
    case 'car': return <svg {...props}><path d="M19 17h2c.6 0 1-.4 1-1v-3c0-.9-.7-1.7-1.5-1.9C18.7 10.6 16 10 16 10s-1.3-1.4-2.2-2.3c-.5-.4-1.1-.7-1.8-.7H5c-.6 0-1.1.4-1.4.9l-1.4 2.9A3.7 3.7 0 0 0 2 12v4c0 .6.4 1 1 1h2" /><circle cx="7" cy="17" r="2" /><circle cx="17" cy="17" r="2" /></svg>;
    case 'search': return <svg {...props}><circle cx="11" cy="11" r="8" /><path d="m21 21-4.3-4.3" /></svg>;
    case 'excel': return <svg {...props}><path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z" /><polyline points="14 2 14 8 20 8" /><path d="m10 13 4 5" /><path d="m14 13-4 5" /></svg>;
    case 'pdf': return <svg {...props}><path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z" /><polyline points="14 2 14 8 20 8" /><line x1="8" y1="13" x2="16" y2="13" /><line x1="8" y1="17" x2="13" y2="17" /></svg>;
    case 'plus': return <svg {...props}><line x1="12" y1="5" x2="12" y2="19" /><line x1="5" y1="12" x2="19" y2="12" /></svg>;
    case 'shield': return <svg {...props}><path d="M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z" /></svg>;
    case 'menu': return <svg {...props}><line x1="4" y1="6" x2="20" y2="6" /><line x1="4" y1="12" x2="20" y2="12" /><line x1="4" y1="18" x2="20" y2="18" /></svg>;
    case 'x': return <svg {...props}><line x1="18" y1="6" x2="6" y2="18" /><line x1="6" y1="6" x2="18" y2="18" /></svg>;
    case 'chevron-down': return <svg {...props}><polyline points="6 9 12 15 18 9" /></svg>;
    case 'chevron-right': return <svg {...props}><polyline points="9 18 15 12 9 6" /></svg>;
    case 'panel-left-close': return <svg {...props}><rect width="18" height="18" x="3" y="3" rx="2" /><path d="M9 3v18" /><path d="m16 15-3-3 3-3" /></svg>;
    case 'panel-left-open': return <svg {...props}><rect width="18" height="18" x="3" y="3" rx="2" /><path d="M9 3v18" /><path d="m14 9 3 3-3 3" /></svg>;
    case 'logout': return <svg {...props}><path d="M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4" /><polyline points="16 17 21 12 16 7" /><line x1="21" y1="12" x2="9" y2="12" /></svg>;
    default: return <svg {...props}><circle cx="12" cy="12" r="8" /></svg>;
  }
}

export function StatusBadge({ status }) {
  const info = APPT_STATUS_META[status] || { label: status || '—', tone: 'secondary' };
  return <span className={`badge ${info.tone}`}>{info.label}</span>;
}

export function PaginationBar({ page, pageSize, total, totalPages, onPageChange, onPageSizeChange }) {
  const safeTotal = Number(total || 0);
  const safePages = Math.max(1, Number(totalPages || 1));
  const safePage = Math.min(Math.max(1, Number(page || 1)), safePages);

  return (
    <div className="pagination-bar">
      <div>
        Trang <strong>{safePage}</strong> / <strong>{safePages}</strong> · Tổng <strong className="tnum">{safeTotal}</strong> bản ghi
      </div>
      <div className="pagination-controls">
        <span>Số dòng:</span>
        <select value={pageSize} onChange={(e) => onPageSizeChange(Number(e.target.value))}>
          <option value={15}>15 / trang</option>
          <option value={25}>25 / trang</option>
          <option value={50}>50 / trang</option>
        </select>
        <button type="button" className="btn xs ghost" disabled={safePage <= 1} onClick={() => onPageChange(safePage - 1)}>
          Trước
        </button>
        <button type="button" className="btn xs ghost" disabled={safePage >= safePages} onClick={() => onPageChange(safePage + 1)}>
          Sau
        </button>
      </div>
    </div>
  );
}

export function Modal({ title, wide = false, onClose, footer, children }) {
  const downOnBackdrop = useRef(false);
  return (
    <div
      className="modal-bg"
      onMouseDown={(e) => { downOnBackdrop.current = e.target === e.currentTarget; }}
      onClick={(e) => {
        if (downOnBackdrop.current && e.target === e.currentTarget) onClose();
        downOnBackdrop.current = false;
      }}
    >
      <div className={`modal ${wide ? 'wide' : ''}`} role="dialog" aria-modal="true">
        <div className="modal-head">
          <h2>{title}</h2>
          <button type="button" className="btn xs gray" onClick={onClose}>Đóng</button>
        </div>
        <div className="modal-body">{children}</div>
        {footer && <div className="modal-foot">{footer}</div>}
      </div>
    </div>
  );
}

export function Drawer({ title, onClose, footer, children }) {
  const downOnBackdrop = useRef(false);
  return (
    <div
      className="drawer-bg"
      onMouseDown={(e) => { downOnBackdrop.current = e.target === e.currentTarget; }}
      onClick={(e) => {
        if (downOnBackdrop.current && e.target === e.currentTarget) onClose();
        downOnBackdrop.current = false;
      }}
    >
      <aside className="drawer">
        <div className="drawer-head">
          <h2>{title}</h2>
          <button type="button" className="btn xs gray" onClick={onClose}>Đóng</button>
        </div>
        <div className="drawer-body">{children}</div>
        {footer && <div className="drawer-foot">{footer}</div>}
      </aside>
    </div>
  );
}

const PIPELINE_STEPS = [
  { key: 'Requested', label: '1. Booked' },
  { key: 'Confirmed', label: '2. Confirmed' },
  { key: 'CheckedIn', label: '3. CheckedIn (RO)' },
  { key: 'AssignedBayAndTech', label: '4. Assigned Bay/Tech' },
  { key: 'InService', label: '5. InService' },
  { key: 'QualityCheck', label: '6. QC' },
  { key: 'ReadyForPickup', label: '7. ReadyForPickup' },
  { key: 'Done', label: '8. Completed' }
];

export function StatePipeline({ status }) {
  if (status === 'Cancelled' || status === 'NoShow' || status === 'Waitlisted' || status === 'Rescheduled') {
    return (
      <div className="stepper">
        <StatusBadge status={status} />
      </div>
    );
  }
  const activeIdx = PIPELINE_STEPS.findIndex((s) => s.key === status);
  return (
    <div className="stepper">
      {PIPELINE_STEPS.map((s, idx) => {
        const cls = idx < activeIdx ? 'done' : idx === activeIdx ? 'active' : '';
        return <span key={s.key} className={`step-chip ${cls}`}>{s.label}</span>;
      })}
    </div>
  );
}

export function SvgBarChart({ data, xKey = 'label', yKey = 'value', color = '#0f766e', unit = '' }) {
  if (!data || data.length === 0) return <div className="muted">Chưa có dữ liệu biểu đồ.</div>;
  const max = Math.max(1, ...data.map((d) => Number(d[yKey] || 0)));
  const w = 560, h = 210, padL = 36, padB = 30, padT = 20, padR = 12;
  const cw = w - padL - padR, ch = h - padT - padB;
  const step = cw / data.length;
  const bw = Math.min(34, step * 0.56);

  return (
    <svg viewBox={`0 0 ${w} ${h}`} style={{ width: '100%', height: 'auto', display: 'block' }}>
      {[0, 0.5, 1].map((t) => (
        <line key={t} x1={padL} y1={padT + ch * (1 - t)} x2={w - padR} y2={padT + ch * (1 - t)} stroke="#e2e8f0" strokeDasharray={t === 0 ? '' : '3 3'} />
      ))}
      {data.map((d, i) => {
        const val = Number(d[yKey] || 0);
        const bh = Math.max(3, (val / max) * ch);
        const x = padL + i * step + (step - bw) / 2;
        const y = padT + ch - bh;
        return (
          <g key={i}>
            <rect x={x} y={y} width={bw} height={bh} rx="4" fill={color} opacity="0.9" />
            <text x={x + bw / 2} y={y - 5} textAnchor="middle" fontSize="10" fontWeight="700" fill="#0f172a">{val}{unit}</text>
            <text x={x + bw / 2} y={h - 9} textAnchor="middle" fontSize="10" fill="#64748b">{String(d[xKey] || '').slice(0, 10)}</text>
          </g>
        );
      })}
    </svg>
  );
}

export function SvgDonutChart({ slices, centerLabel = 'Lịch hẹn' }) {
  const total = slices.reduce((a, b) => a + Number(b.value || 0), 0);
  const denom = total || 1;
  const r = 54, c = 2 * Math.PI * r;
  let off = 0;

  return (
    <div style={{ display: 'flex', alignItems: 'center', gap: 18, flexWrap: 'wrap' }}>
      <svg width="156" height="156" viewBox="0 0 160 160">
        <circle cx="80" cy="80" r={r} fill="none" stroke="#f1f5f9" strokeWidth="20" />
        {slices.map((s, idx) => {
          const f = Number(s.value || 0) / denom;
          const el = (
            <circle
              key={idx} cx="80" cy="80" r={r} fill="none" stroke={s.color} strokeWidth="20"
              strokeDasharray={`${f * c} ${c}`} strokeDashoffset={-off} transform="rotate(-90 80 80)"
            />
          );
          off += f * c;
          return el;
        })}
        <text x="80" y="76" textAnchor="middle" fontSize="22" fontWeight="800" fill="#0f172a">{total}</text>
        <text x="80" y="94" textAnchor="middle" fontSize="10.5" fill="#64748b">{centerLabel}</text>
      </svg>
      <div style={{ display: 'flex', flexDirection: 'column', gap: 6, flex: 1, minWidth: 140 }}>
        {slices.map((s, idx) => (
          <div key={idx} style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', fontSize: 12.5 }}>
            <span style={{ display: 'inline-flex', alignItems: 'center', gap: 7 }}>
              <span style={{ width: 9, height: 9, borderRadius: 3, background: s.color }} />
              {s.label}
            </span>
            <strong className="tnum">{s.value}</strong>
          </div>
        ))}
      </div>
    </div>
  );
}

export function SvgHorizontalBars({ items, labelKey = 'label', valueKey = 'value', maxVal = 100, unit = '%', color = '#0284c7' }) {
  if (!items || items.length === 0) return <div className="muted">Chưa có dữ liệu.</div>;
  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 8 }}>
      {items.map((it, idx) => {
        const val = Number(it[valueKey] || 0);
        const pct = Math.min(100, Math.max(2, (val / Math.max(1, maxVal)) * 100));
        return (
          <div key={idx}>
            <div style={{ display: 'flex', justifyContent: 'space-between', fontSize: 12, marginBottom: 3 }}>
              <span style={{ fontWeight: 600 }}>{it[labelKey]}</span>
              <strong className="tnum">{val}{unit}</strong>
            </div>
            <div style={{ height: 9, background: '#f1f5f9', borderRadius: 99, overflow: 'hidden' }}>
              <div style={{ width: `${pct}%`, height: '100%', background: color, borderRadius: 99 }} />
            </div>
          </div>
        );
      })}
    </div>
  );
}
