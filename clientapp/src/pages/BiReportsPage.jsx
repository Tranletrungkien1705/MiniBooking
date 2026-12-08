import React, { useEffect, useState } from 'react';
import { api, fmtMoney } from '../api';
import { Icon, PaginationBar, SvgBarChart, SvgDonutChart, SvgHorizontalBars, TableExportButtons } from '../components/UiKit';

export default function BiReportsPage({ onToast, refreshKey }) {
  const [from, setFrom] = useState(() => new Date(Date.now() - 7 * 86400000).toISOString().slice(0, 10));
  const [to, setTo] = useState(() => new Date(Date.now() + 7 * 86400000).toISOString().slice(0, 10));
  const [dealer, setDealer] = useState('');
  const [report, setReport] = useState(null);
  const [loading, setLoading] = useState(true);

  const [bayPage, setBayPage] = useState(1);
  const [bayPageSize, setBayPageSize] = useState(15);
  const [techPage, setTechPage] = useState(1);
  const [techPageSize, setTechPageSize] = useState(15);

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

  const k = report?.kpis || {};
  const bayRows = report?.bayStats || [];
  const techRows = report?.techStats || [];

  const baySlice = bayRows.slice((bayPage - 1) * bayPageSize, bayPage * bayPageSize);
  const techSlice = techRows.slice((techPage - 1) * techPageSize, techPage * techPageSize);

  return (
    <div>
      <div className="card">
        <div className="card-header">
          <div>
            <h3 className="card-title">Báo cáo Quản trị Xưởng &amp; Phân tích BI (Workshop Booking Intelligence)</h3>
            <div className="muted">Công suất khoang, Tỷ lệ No-Show, Năng suất KTV, On-Time Delivery SLA &amp; Phễu giữ chân CSKH</div>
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
            <TableExportButtons
              title={`BaoCaoBI_${from}_${to}`}
              columns={['Mã khoang', 'Tên khoang', 'Loại', 'Số ca', 'Phút đặt', 'Công suất (p)', 'Tỷ lệ lấp đầy (%)']}
              rows={bayRows.map((b) => [b.code, b.name, b.bayType, b.jobs, b.bookedMinutes, b.availableMinutes, b.utilizationPct])}
              onToast={onToast}
            />
          </div>
        </div>

        <div className="kpi-grid" style={{ marginBottom: 0 }}>
          <div className="kpi">
            <div className="kpi-top"><span className="kpi-label">Bay Utilization %</span><span className="kpi-icon"><Icon name="wrench" /></span></div>
            <div className="kpi-val">{k.bayUtilizationPct ?? 0}%</div>
            <div className="kpi-sub">Tỷ lệ lấp đầy khoang toàn xưởng</div>
          </div>
          <div className="kpi">
            <div className="kpi-top"><span className="kpi-label">No-Show Rate %</span><span className="kpi-icon"><Icon name="shield" /></span></div>
            <div className="kpi-val" style={{ color: (k.noShowRatePct || 0) > 8 ? 'var(--err)' : 'var(--text)' }}>{k.noShowRatePct ?? 0}%</div>
            <div className="kpi-sub">Show-up: {k.showUpRatePct ?? 0}% · Cancel: {k.cancelRatePct ?? 0}%</div>
          </div>
          <div className="kpi">
            <div className="kpi-top"><span className="kpi-label">On-Time Delivery SLA</span><span className="kpi-icon"><Icon name="clock" /></span></div>
            <div className="kpi-val" style={{ color: 'var(--ok)' }}>{k.onTimeDeliverySlaPct ?? 0}%</div>
            <div className="kpi-sub">Xác nhận TB: {k.avgConfirmSlaMin ?? 0}p · Check-in: {k.avgCheckInWaitMin ?? 0}p</div>
          </div>
          <div className="kpi">
            <div className="kpi-top"><span className="kpi-label">Doanh thu Dự kiến / Thực tế</span><span className="kpi-icon"><Icon name="chart" /></span></div>
            <div className="kpi-val">{fmtMoney(k.realizedRevenue)}</div>
            <div className="kpi-sub">Dự toán: {fmtMoney(k.estimatedRevenue)} · ARO: {fmtMoney(k.aro)}</div>
          </div>
          <div className="kpi">
            <div className="kpi-top"><span className="kpi-label">Tỷ lệ chuyển đổi CSKH</span><span className="kpi-icon"><Icon name="bell" /></span></div>
            <div className="kpi-val">{k.careConversionRatePct ?? 0}%</div>
            <div className="kpi-sub">Tỷ lệ liên hệ: {k.careContactRatePct ?? 0}%</div>
          </div>
        </div>
      </div>

      {loading && <div className="card muted">Đang tổng hợp báo cáo BI...</div>}

      {!loading && report && (
        <>
          <div className="charts-grid">
            <div className="card">
              <div className="card-header">
                <h3 className="card-title">Công suất sử dụng theo từng Khoang dịch vụ (Bay Utilization %)</h3>
              </div>
              <SvgBarChart data={bayRows} xKey="code" yKey="utilizationPct" color="#0f766e" unit="%" />
            </div>

            <div className="card">
              <div className="card-header">
                <h3 className="card-title">Xu hướng Lịch hẹn theo Ngày (Bookings Trend)</h3>
              </div>
              <SvgBarChart data={report.dailyTrend || []} xKey="date" yKey="total" color="#0284c7" />
            </div>

            <div className="card">
              <div className="card-header">
                <h3 className="card-title">Năng suất &amp; Phân bổ Kỹ thuật viên (Technician Productivity %)</h3>
              </div>
              <SvgHorizontalBars items={techRows} labelKey="name" valueKey="productivityPct" maxVal={130} unit="%" color="#7c3aed" />
            </div>

            <div className="card">
              <div className="card-header">
                <h3 className="card-title">Phễu giữ chân CSKH &amp; Phân tích Hủy / No-Show</h3>
              </div>
              <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 14, alignItems: 'center' }}>
                <SvgHorizontalBars items={report.careFunnel || []} labelKey="stage" valueKey="count" maxVal={Math.max(1, ...(report.careFunnel || []).map((x) => x.count))} unit=" xe" color="#059669" />
                <SvgDonutChart
                  centerLabel="Hủy/NoShow"
                  slices={(report.reasonBreakdown || []).length > 0
                    ? report.reasonBreakdown.map((r, i) => ({
                        label: r.fault,
                        value: r.count,
                        color: ['#dc2626', '#d97706', '#0284c7', '#64748b'][i % 4]
                      }))
                    : [{ label: 'Không phát sinh hủy', value: 1, color: '#059669' }]}
                />
              </div>
            </div>
          </div>

          <div className="card">
            <div className="card-header">
              <h3 className="card-title">Chi tiết Công suất Khoang dịch vụ</h3>
              <TableExportButtons
                title="ChiTietCongSuatKhoang"
                columns={['Mã khoang', 'Tên khoang', 'Loại khoang', 'Số ca', 'Phút đặt', 'Phút thực', 'Công suất sẵn sàng', 'Utilization (%)']}
                rows={bayRows.map((b) => [b.code, b.name, b.bayType, b.jobs, b.bookedMinutes, b.actualMinutes, b.availableMinutes, b.utilizationPct])}
                onToast={onToast}
              />
            </div>
            <div className="table-wrap">
              <table>
                <thead>
                  <tr>
                    <th>Mã khoang</th>
                    <th>Tên khoang</th>
                    <th>Loại khoang</th>
                    <th>Số lượt xe</th>
                    <th>Phút đặt lịch</th>
                    <th>Phút thực tế</th>
                    <th>Công suất khả dụng</th>
                    <th>Utilization (%)</th>
                  </tr>
                </thead>
                <tbody>
                  {baySlice.map((b) => (
                    <tr key={b.code}>
                      <td className="mono"><strong>{b.code}</strong></td>
                      <td>{b.name}</td>
                      <td>{b.bayType}</td>
                      <td className="tnum">{b.jobs}</td>
                      <td className="tnum">{b.bookedMinutes}p</td>
                      <td className="tnum">{b.actualMinutes}p</td>
                      <td className="tnum">{b.availableMinutes}p</td>
                      <td><span className={`badge ${b.utilizationPct >= 75 ? 'success' : 'info'}`}>{b.utilizationPct}%</span></td>
                    </tr>
                  ))}
                </tbody>
              </table>
              <PaginationBar
                page={bayPage}
                pageSize={bayPageSize}
                total={bayRows.length}
                totalPages={Math.max(1, Math.ceil(bayRows.length / bayPageSize))}
                onPageChange={setBayPage}
                onPageSizeChange={(ps) => { setBayPageSize(ps); setBayPage(1); }}
              />
            </div>
          </div>

          <div className="card">
            <div className="card-header">
              <h3 className="card-title">Chi tiết Năng suất Kỹ thuật viên (Technician Productivity)</h3>
              <TableExportButtons
                title="NangSuatKyThuatVien"
                columns={['Mã KTV', 'Họ tên', 'Cấp bậc', 'Số ca', 'Phút giao', 'Phút thực', 'Tỷ lệ giao (%)', 'Hiệu suất (%)', 'Rework', 'Doanh thu']}
                rows={techRows.map((t) => [t.code, t.name, t.skillLevel, t.jobs, t.assignedMinutes, t.actualMinutes, t.allocationRatePct, t.productivityPct, t.reworkCount, t.revenue])}
                onToast={onToast}
              />
            </div>
            <div className="table-wrap">
              <table>
                <thead>
                  <tr>
                    <th>Mã KTV</th>
                    <th>Họ tên</th>
                    <th>Cấp bậc / Tổ</th>
                    <th>Số ca</th>
                    <th>Phút giao / Thực tế</th>
                    <th>Tỷ lệ phân bổ (%)</th>
                    <th>Hiệu suất (%)</th>
                    <th>Rework</th>
                    <th>Doanh thu tạo ra</th>
                  </tr>
                </thead>
                <tbody>
                  {techSlice.map((t) => (
                    <tr key={t.code}>
                      <td className="mono"><strong>{t.code}</strong></td>
                      <td><strong>{t.name}</strong></td>
                      <td>{t.skillLevel} · {t.teamCode}</td>
                      <td className="tnum">{t.jobs}</td>
                      <td className="tnum">{t.assignedMinutes}p / {t.actualMinutes}p</td>
                      <td className="tnum">{t.allocationRatePct}%</td>
                      <td><span className={`badge ${t.productivityPct >= 100 ? 'success' : 'warning'}`}>{t.productivityPct}%</span></td>
                      <td className="tnum">{t.reworkCount}</td>
                      <td className="tnum">{fmtMoney(t.revenue)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
              <PaginationBar
                page={techPage}
                pageSize={techPageSize}
                total={techRows.length}
                totalPages={Math.max(1, Math.ceil(techRows.length / techPageSize))}
                onPageChange={setTechPage}
                onPageSizeChange={(ps) => { setTechPageSize(ps); setTechPage(1); }}
              />
            </div>
          </div>
        </>
      )}
    </div>
  );
}
