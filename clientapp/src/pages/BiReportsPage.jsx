import React, { useEffect, useState } from 'react';
import { api, exportTable, fmtDT, fmtMoney } from '../api';
import { Icon, PaginationBar, SvgBarChart, SvgDonutChart, SvgHorizontalBars } from '../components/UiKit';
import { useVinaPageExport } from '../vinacore-ui';

export default function BiReportsPage({ onToast, refreshKey }) {
  const [from, setFrom] = useState(() => new Date(Date.now() - 7 * 86400000).toISOString().slice(0, 10));
  const [to, setTo] = useState(() => new Date(Date.now() + 7 * 86400000).toISOString().slice(0, 10));
  const [dealer, setDealer] = useState('');
  const [tab, setTab] = useState('R01');
  const [report, setReport] = useState(null);
  const [loading, setLoading] = useState(true);

  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(15);

  const load = async () => {
    setLoading(true);
    try {
      const qs = new URLSearchParams({ from, to, ...(dealer ? { dealer } : {}) });
      const res = await api(`/api/v1/reports/bi?${qs}`);
      setReport(res);
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') onToast(false, e.message);
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => { load(); }, [from, to, dealer, refreshKey]);
  useEffect(() => { setPage(1); }, [tab]);

  const k = report?.kpis || {};
  const bayRows = report?.bayStats || [];
  const techRows = report?.techStats || [];
  const noShowRows = report?.noShowDetails || [];
  const partsRows = report?.partsReadiness || [];
  const dep = report?.revenueReconciliation || {};
  const sla = report?.slaBreaches || {};
  const aud = report?.auditCompliance || {};

  const paginate = (rows) => rows.slice((page - 1) * pageSize, page * pageSize);

  const biExportSpec = (() => {
    switch (tab) {
      case 'R02':
        return {
          title: 'Báo cáo BI · Năng suất Kỹ thuật viên',
          slug: `minibooking-bi-nang-suat-ktv-${from}-${to}`,
          cols: ['Mã KTV', 'Họ tên', 'Cấp bậc', 'Số ca', 'Phút giao', 'Phút thực', 'Phân bổ (%)', 'Hiệu suất (%)', 'Rework', 'Doanh thu'],
          rows: techRows.map((t) => [t.code, t.name, t.skillLevel, t.jobs, t.assignedMinutes, t.actualMinutes, t.allocationRatePct, t.productivityPct, t.reworkCount, t.revenue])
        };
      case 'R03':
        return {
          title: 'Báo cáo BI · Phân tích No-Show & Hủy lịch',
          slug: `minibooking-bi-noshow-${from}-${to}`,
          cols: ['Mã hẹn', 'Khách hàng', 'SĐT', 'Biển số', 'Trạng thái', 'Mã lý do', 'Trách nhiệm', 'Tiền cọc'],
          rows: noShowRows.map((x) => [x.code, x.customerName, x.phone, x.plate || '', x.status, x.reasonCode || '', x.fault, x.depositStatus])
        };
      case 'R04':
        return {
          title: 'Báo cáo BI · Doanh thu & Tiền cọc Dịch vụ',
          slug: `minibooking-bi-doanh-thu-${from}-${to}`,
          cols: ['Ngày', 'Số lượt', 'Doanh thu (VND)'],
          rows: (report?.dailyTrend || []).map((d) => [d.date, d.total ?? 0, d.revenue ?? 0])
        };
      case 'R05':
        return {
          title: 'Báo cáo BI · Phễu Giữ chân CSKH & SLA',
          slug: `minibooking-bi-cskh-sla-${from}-${to}`,
          cols: ['Giai đoạn CSKH', 'Số lượng'],
          rows: (report?.careFunnel || []).map((f) => [f.stage, f.count])
        };
      case 'R07':
        return {
          title: 'Báo cáo BI · Sẵn sàng Phụ tùng T+1/T+2',
          slug: `minibooking-bi-phu-tung-${from}-${to}`,
          cols: ['Mã hẹn', 'Khách hàng', 'Biển số', 'Gói dịch vụ', 'Thời gian hẹn', 'Tình trạng PT'],
          rows: partsRows.map((p) => [p.code, p.customerName, p.plate || '', p.serviceType, fmtDT(p.preferredAt), p.partsPreCheckStatus])
        };
      default:
        return {
          title: `Báo cáo BI · Công suất Khoang (${from} → ${to})`,
          slug: `minibooking-bi-cong-suat-khoang-${from}-${to}`,
          cols: ['Mã khoang', 'Tên khoang', 'Loại', 'Số ca', 'Phút đặt', 'Phút thực', 'Khả dụng', 'Tỷ lệ lấp đầy (%)'],
          rows: bayRows.map((b) => [b.code, b.name, b.bayType, b.jobs, b.bookedMinutes, b.actualMinutes, b.availableMinutes, b.utilizationPct])
        };
    }
  })();

  useVinaPageExport(
    {
      title: biExportSpec.title,
      onExportExcel: () => exportTable('xlsx', biExportSpec.title, biExportSpec.cols, biExportSpec.rows, biExportSpec.slug),
      onExportPdf: () => exportTable('pdf', biExportSpec.title, biExportSpec.cols, biExportSpec.rows, biExportSpec.slug)
    },
    [tab, report, from, to]
  );

  return (
    <div>
      <div className="card">
        <div className="card-header">
          <div>
            <h3 className="card-title">Báo cáo Quản trị Xưởng &amp; Phân tích BI 8 Góc nhìn (R01–R08)</h3>
            <div className="muted">Công suất khoang, Năng suất KTV, No-Show &amp; Tiền cọc, CSKH, SLA Chờ, Phụ tùng T+1/T+2 &amp; NĐ 13 Consent</div>
          </div>
          <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', alignItems: 'center' }}>
            <input type="date" style={{ width: 140 }} value={from} onChange={(e) => setFrom(e.target.value)} />
            <span>→</span>
            <input type="date" style={{ width: 140 }} value={to} onChange={(e) => setTo(e.target.value)} />
            <select style={{ width: 165 }} value={dealer} onChange={(e) => setDealer(e.target.value)}>
              <option value="">Tất cả chi nhánh</option>
              <option value="VN001">VN001 - Cầu Giấy</option>
              <option value="VN002">VN002 - Long Biên</option>
              <option value="VN003">VN003 - Quận 7</option>
            </select>
          </div>
        </div>

        <div className="kpi-grid" style={{ marginBottom: 0 }}>
          <div className="kpi"><div className="kpi-top"><span className="kpi-label">R01 · Bay Utilization %</span><span className="kpi-icon"><Icon name="wrench" /></span></div><div className="kpi-val">{k.bayUtilizationPct ?? 0}%</div><div className="kpi-sub">Tỷ lệ lấp đầy khoang toàn xưởng</div></div>
          <div className="kpi"><div className="kpi-top"><span className="kpi-label">R03 · No-Show &amp; Show-Up</span><span className="kpi-icon"><Icon name="shield" /></span></div><div className="kpi-val" style={{ color: (k.noShowRatePct || 0) > 8 ? 'var(--err)' : 'var(--text)' }}>{k.noShowRatePct ?? 0}%</div><div className="kpi-sub">Show-up: {k.showUpRatePct ?? 0}% · Hủy: {k.cancelRatePct ?? 0}%</div></div>
          <div className="kpi"><div className="kpi-top"><span className="kpi-label">R06 · On-Time SLA &amp; Wait</span><span className="kpi-icon"><Icon name="clock" /></span></div><div className="kpi-val" style={{ color: 'var(--ok)' }}>{k.onTimeDeliverySlaPct == null ? '—' : `${k.onTimeDeliverySlaPct}%`}</div><div className="kpi-sub">Confirm: {k.avgConfirmSlaMin == null ? '—' : `${k.avgConfirmSlaMin} phút`} · Check-in: {k.avgCheckInWaitMin == null ? '—' : `${k.avgCheckInWaitMin} phút`}</div></div>
          <div className="kpi"><div className="kpi-top"><span className="kpi-label">R04 · Doanh thu &amp; ARO</span><span className="kpi-icon"><Icon name="chart" /></span></div><div className="kpi-val">{fmtMoney(k.realizedRevenue)}</div><div className="kpi-sub">Dự toán: {fmtMoney(k.estimatedRevenue)} · ARO: {fmtMoney(k.aro)}</div></div>
          <div className="kpi"><div className="kpi-top"><span className="kpi-label">R05/R07 · CSKH &amp; Phụ tùng</span><span className="kpi-icon"><Icon name="bell" /></span></div><div className="kpi-val">{k.careConversionRatePct ?? 0}%</div><div className="kpi-sub">Rủi ro thiếu PT: {k.partsShortageRiskCount ?? 0} xe · ZNS: {aud.znsOptInPct == null ? '—' : `${aud.znsOptInPct}%`}</div></div>
        </div>
      </div>

      <div className="card" style={{ padding: '10px 14px', display: 'flex', gap: 6, flexWrap: 'wrap' }}>
        <button type="button" className={`btn xs ${tab === 'R01' ? '' : 'ghost'}`} onClick={() => setTab('R01')}>R01 Khoang &amp; Heatmap</button>
        <button type="button" className={`btn xs ${tab === 'R02' ? '' : 'ghost'}`} onClick={() => setTab('R02')}>R02 Năng suất KTV</button>
        <button type="button" className={`btn xs ${tab === 'R03' ? '' : 'ghost'}`} onClick={() => setTab('R03')}>R03 No-Show &amp; Lỗi ({noShowRows.length})</button>
        <button type="button" className={`btn xs ${tab === 'R04' ? '' : 'ghost'}`} onClick={() => setTab('R04')}>R04 Doanh thu &amp; Tiền cọc</button>
        <button type="button" className={`btn xs ${tab === 'R05' ? '' : 'ghost'}`} onClick={() => setTab('R05')}>R05 Phễu CSKH &amp; SLA/Audit</button>
        <button type="button" className={`btn xs ${tab === 'R07' ? '' : 'ghost'}`} onClick={() => setTab('R07')}>R07 Phụ tùng T+1/T+2 ({partsRows.length})</button>
      </div>

      {loading && <div className="card muted">Đang tổng hợp báo cáo BI...</div>}

      {!loading && report && tab === 'R01' && (
        <>
          <div className="charts-grid">
            <div className="card"><div className="card-header"><h3 className="card-title">Tỷ lệ Lấp đầy theo từng Khoang (%)</h3></div><SvgBarChart data={bayRows} xKey="code" yKey="utilizationPct" color="#0f766e" unit="%" /></div>
            <div className="card"><div className="card-header"><h3 className="card-title">Heatmap Tải Khoang theo Giờ (%)</h3></div><SvgBarChart data={report.hourlyUtilization || []} xKey="hour" yKey="utilizationPct" color="#0284c7" unit="%" /></div>
          </div>
          <div className="card">
            <div className="card-header">
              <h3 className="card-title">Chi tiết Công suất Khoang dịch vụ</h3>
            </div>
            <div className="table-wrap">
              <table>
                <thead><tr><th>Mã khoang</th><th>Tên khoang</th><th>Loại khoang</th><th>Số lượt xe</th><th>Phút đặt</th><th>Phút thực</th><th>Khả dụng</th><th>Utilization (%)</th></tr></thead>
                <tbody>
                  {paginate(bayRows).map((b) => (
                    <tr key={b.code}><td className="mono"><strong>{b.code}</strong></td><td>{b.name}</td><td>{b.bayType}</td><td className="tnum">{b.jobs}</td><td className="tnum">{b.bookedMinutes}p</td><td className="tnum">{b.actualMinutes}p</td><td className="tnum">{b.availableMinutes}p</td><td><span className={`badge ${b.utilizationPct >= 75 ? 'success' : 'info'}`}>{b.utilizationPct}%</span></td></tr>
                  ))}
                </tbody>
              </table>
              <PaginationBar page={page} pageSize={pageSize} total={bayRows.length} totalPages={Math.max(1, Math.ceil(bayRows.length / pageSize))} onPageChange={setPage} onPageSizeChange={(ps) => { setPageSize(ps); setPage(1); }} />
            </div>
          </div>
        </>
      )}

      {!loading && report && tab === 'R02' && (
        <div className="card">
          <div className="card-header">
            <h3 className="card-title">Chi tiết Năng suất Kỹ thuật viên (Technician Productivity)</h3>
          </div>
          <div style={{ marginBottom: 16 }}><SvgHorizontalBars items={techRows} labelKey="name" valueKey="productivityPct" maxVal={130} unit="%" color="#7c3aed" /></div>
          <div className="table-wrap">
            <table>
              <thead><tr><th>Mã KTV</th><th>Họ tên</th><th>Cấp bậc / Tổ</th><th>Số ca</th><th>Phút giao / Thực</th><th>Phân bổ (%)</th><th>Hiệu suất (%)</th><th>Rework</th><th>Doanh thu</th></tr></thead>
              <tbody>
                {paginate(techRows).map((t) => (
                  <tr key={t.code}><td className="mono"><strong>{t.code}</strong></td><td><strong>{t.name}</strong></td><td>{t.skillLevel} · {t.teamCode}</td><td className="tnum">{t.jobs}</td><td className="tnum">{t.assignedMinutes}p / {t.actualMinutes}p</td><td className="tnum">{t.allocationRatePct}%</td><td><span className={`badge ${t.productivityPct >= 100 ? 'success' : 'warning'}`}>{t.productivityPct}%</span></td><td className="tnum">{t.reworkCount}</td><td className="tnum">{fmtMoney(t.revenue)}</td></tr>
                ))}
              </tbody>
            </table>
            <PaginationBar page={page} pageSize={pageSize} total={techRows.length} totalPages={Math.max(1, Math.ceil(techRows.length / pageSize))} onPageChange={setPage} onPageSizeChange={(ps) => { setPageSize(ps); setPage(1); }} />
          </div>
        </div>
      )}

      {!loading && report && tab === 'R03' && (
        <div className="card">
          <div className="card-header">
            <h3 className="card-title">R03 · Chi tiết Khách Hủy lịch / No-Show &amp; Phân bổ Trách nhiệm</h3>
          </div>
          <div className="table-wrap">
            <table>
              <thead><tr><th>Mã hẹn</th><th>Khách hàng / SĐT</th><th>Biển số</th><th>Giờ hẹn</th><th>Trạng thái</th><th>Trách nhiệm</th><th>Lý do / Tiền cọc</th></tr></thead>
              <tbody>
                {noShowRows.length === 0 && <tr><td colSpan={7} className="muted">Không có lịch No-Show hoặc Hủy trong kỳ.</td></tr>}
                {paginate(noShowRows).map((r) => (
                  <tr key={r.code}><td className="mono"><strong>{r.code}</strong></td><td><strong>{r.customerName}</strong><div className="muted mono">{r.phone}</div></td><td className="mono">{r.plate || '—'}</td><td className="tnum">{fmtDT(r.preferredAt)}</td><td><span className={`badge ${r.status === 'NoShow' ? 'danger' : 'warning'}`}>{r.status}</span></td><td>{r.fault}</td><td>{r.cancelReason || r.reasonCode || '—'} · Cọc: {r.depositStatus}</td></tr>
                ))}
              </tbody>
            </table>
            <PaginationBar page={page} pageSize={pageSize} total={noShowRows.length} totalPages={Math.max(1, Math.ceil(noShowRows.length / pageSize))} onPageChange={setPage} onPageSizeChange={(ps) => { setPageSize(ps); setPage(1); }} />
          </div>
        </div>
      )}

      {!loading && report && tab === 'R04' && (
        <div className="card">
          <div className="card-header"><h3 className="card-title">R04 · Đối soát Doanh thu &amp; Tiền cọc Giữ chỗ Dịch vụ</h3></div>
          <div className="kpi-grid">
            <div className="kpi"><div className="kpi-label">Tiền cọc Đang giữ (Held)</div><div className="kpi-val">{fmtMoney(dep.heldAmount)}</div><div className="kpi-sub">{dep.heldCount ?? 0} lịch hẹn đang giữ cọc</div></div>
            <div className="kpi"><div className="kpi-label">Đã cấn trừ (Applied)</div><div className="kpi-val" style={{ color: 'var(--ok)' }}>{fmtMoney(dep.appliedAmount)}</div></div>
            <div className="kpi"><div className="kpi-label">Đã hoàn trả (Refunded)</div><div className="kpi-val">{fmtMoney(dep.refundedAmount)}</div></div>
            <div className="kpi"><div className="kpi-label">Khấu trừ No-Show (Forfeited)</div><div className="kpi-val" style={{ color: 'var(--warn)' }}>{fmtMoney(dep.forfeitedAmount)}</div></div>
          </div>
          <SvgBarChart data={report.dailyTrend || []} xKey="date" yKey="revenue" color="#0284c7" />
        </div>
      )}

      {!loading && report && tab === 'R05' && (
        <div className="charts-grid">
          <div className="card">
            <div className="card-header"><h3 className="card-title">R05 · Phễu giữ chân CSKH &amp; Nguồn Hủy</h3></div>
            <SvgHorizontalBars items={report.careFunnel || []} labelKey="stage" valueKey="count" maxVal={Math.max(1, ...(report.careFunnel || []).map((x) => x.count))} unit=" xe" color="#059669" />
            <div style={{ marginTop: 14 }}>
              <SvgDonutChart centerLabel="Hủy/NoShow" slices={(report.reasonBreakdown || []).length > 0 ? report.reasonBreakdown.map((r, i) => ({ label: r.fault, value: r.count, color: ['#dc2626', '#d97706', '#0284c7', '#64748b'][i % 4] })) : [{ label: 'Sạch', value: 1, color: '#059669' }]} />
            </div>
          </div>
          <div className="card">
            <div className="card-header"><h3 className="card-title">R06 &amp; R08 · Vi phạm SLA &amp; Tuân thủ NĐ 13/2023</h3></div>
            <div className="kpi-grid">
              <div className="kpi"><div className="kpi-label">Xác nhận chậm &gt;15p</div><div className="kpi-val">{sla.confirmOver15m ?? 0}</div></div>
              <div className="kpi"><div className="kpi-label">Check-in trễ &gt;10p</div><div className="kpi-val">{sla.checkInOver10m ?? 0}</div></div>
              <div className="kpi"><div className="kpi-label">Giao xe quá dự kiến</div><div className="kpi-val">{sla.deliveryOverdue ?? 0}</div></div>
              <div className="kpi"><div className="kpi-label">Ngoại lệ / Mở lại lịch</div><div className="kpi-val">{aud.reopenOverrides ?? 0}</div></div>
              <div className="kpi"><div className="kpi-label">Tỷ lệ Consent NĐ 13</div><div className="kpi-val" style={{ color: 'var(--ok)' }}>{aud.nd13ConsentPct == null ? '—' : `${aud.nd13ConsentPct}%`}</div></div>
              <div className="kpi"><div className="kpi-label">Tỷ lệ ZNS Opt-In</div><div className="kpi-val" style={{ color: 'var(--ok)' }}>{aud.znsOptInPct == null ? '—' : `${aud.znsOptInPct}%`}</div></div>
            </div>
          </div>
        </div>
      )}

      {!loading && report && tab === 'R07' && (
        <div className="card">
          <div className="card-header">
            <h3 className="card-title">R07 · Rủi ro Sẵn sàng Phụ tùng cho Lịch hẹn T+1 / T+2</h3>
          </div>
          <div className="table-wrap">
            <table>
              <thead><tr><th>Mã hẹn</th><th>Khách hàng</th><th>Biển số</th><th>Gói dịch vụ</th><th>Thời gian hẹn</th><th>Kiểm tra Phụ tùng T-24h</th></tr></thead>
              <tbody>
                {partsRows.length === 0 && <tr><td colSpan={6} className="muted">Không có lịch sắp tới cần kiểm tra phụ tùng.</td></tr>}
                {paginate(partsRows).map((p) => (
                  <tr key={p.code}><td className="mono"><strong>{p.code}</strong></td><td>{p.customerName}</td><td className="mono">{p.plate || '—'}</td><td>{p.serviceType}</td><td className="tnum">{fmtDT(p.preferredAt)}</td><td><span className={`badge ${p.partsPreCheckStatus === 'ShortageRisk' ? 'danger' : 'success'}`}>{p.partsPreCheckStatus}</span></td></tr>
                ))}
              </tbody>
            </table>
            <PaginationBar page={page} pageSize={pageSize} total={partsRows.length} totalPages={Math.max(1, Math.ceil(partsRows.length / pageSize))} onPageChange={setPage} onPageSizeChange={(ps) => { setPageSize(ps); setPage(1); }} />
          </div>
        </div>
      )}
    </div>
  );
}