import React, { useCallback, useEffect, useState } from 'react';
import { api, fmtDT } from '../api';
import { Drawer } from './UiKit';

const RULE_TYPE_LABEL = {
  SlaEscalation: 'Leo thang SLA',
  NoShowAutoRecover: 'Tự động phục hồi No-Show',
  WaitlistAutoFill: 'Tự động lấp Waitlist',
  AutoConfirm: 'Tự động xác nhận'
};

export default function SlaAutomationDrawer({ open, onClose, onToast, onOpenDetail }) {
  const [tab, setTab] = useState('breaches'); // 'breaches' | 'rules'
  const [loading, setLoading] = useState(false);
  const [rules, setRules] = useState([]);
  const [escalations, setEscalations] = useState({ items: [], summary: { escalated: 0, acknowledged: 0, resolved: 0 } });
  const [statusFilter, setStatusFilter] = useState('all');
  const [scanning, setScanning] = useState(false);
  const [dryRunResult, setDryRunResult] = useState(null);
  const [dryRunBusyId, setDryRunBusyId] = useState(null);

  const [editingRule, setEditingRule] = useState(null);
  const [ruleForm, setRuleForm] = useState({
    code: '',
    name: '',
    description: '',
    ruleType: 'SlaEscalation',
    triggerEvent: 'SlaBreach',
    targetStatus: 'Requested',
    slaThresholdMinutes: 30,
    actionType: 'EscalateAndNotify',
    escalateToRole: 'Quản đốc Xưởng',
    notifyChannel: 'ZNS+SMS',
    priority: 1,
    active: true
  });
  const [savingRule, setSavingRule] = useState(false);

  const loadAll = useCallback(async () => {
    if (!open) return;
    setLoading(true);
    try {
      const qs = statusFilter !== 'all' ? `?status=${encodeURIComponent(statusFilter)}` : '';
      const [rulesRes, slaRes] = await Promise.all([
        api('/api/v1/automation-rules'),
        api(`/api/v1/sla-escalations${qs}`)
      ]);
      setRules(rulesRes.items || []);
      setEscalations(slaRes);
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED' && onToast) onToast(false, e.message);
    } finally {
      setLoading(false);
    }
  }, [open, statusFilter, onToast]);

  useEffect(() => {
    loadAll();
  }, [loadAll]);

  if (!open) return null;

  const handleScanSla = async () => {
    setScanning(true);
    try {
      const res = await api('/api/v1/sla-escalations/scan', { method: 'POST', body: {} });
      onToast?.(true, `Đã quét ${res.scannedRules} chính sách SLA · Phát hiện mới ${res.newEscalations} vi phạm.`);
      await loadAll();
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') onToast?.(false, e.message);
    } finally {
      setScanning(false);
    }
  };

  const handleAcknowledge = async (id) => {
    try {
      await api(`/api/v1/sla-escalations/${id}/acknowledge`, { method: 'POST', body: {} });
      onToast?.(true, 'Đã xác nhận xử lý cảnh báo SLA.');
      await loadAll();
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') onToast?.(false, e.message);
    }
  };

  const handleDryRun = async (rule) => {
    setDryRunBusyId(rule.id);
    try {
      const res = await api(`/api/v1/automation-rules/${rule.id}/dry-run`, { method: 'POST', body: {} });
      setDryRunResult(res);
      onToast?.(true, `Chạy thử ${rule.code}: khớp ${res.matchedCount} lịch hẹn vượt ngưỡng ${rule.slaThresholdMinutes} phút.`);
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') onToast?.(false, e.message);
    } finally {
      setDryRunBusyId(null);
    }
  };

  const startCreateRule = () => {
    setEditingRule('new');
    setRuleForm({
      code: `AUTO-SLA-${String(rules.length + 1).padStart(2, '0')}`,
      name: 'Cảnh báo lịch chưa phân khoang quá 20 phút',
      description: 'Quét lịch đã Check-in quá 20 phút chưa gán khoang & KTV',
      ruleType: 'SlaEscalation',
      triggerEvent: 'SlaBreach',
      targetStatus: 'CheckedIn',
      slaThresholdMinutes: 20,
      actionType: 'EscalateAndNotify',
      escalateToRole: 'Quản đốc Xưởng',
      notifyChannel: 'ZNS+SMS',
      priority: rules.length + 1,
      active: true
    });
  };

  const startEditRule = (r) => {
    setEditingRule(r.id);
    setRuleForm({
      code: r.code,
      name: r.name,
      description: r.description || '',
      ruleType: r.ruleType,
      triggerEvent: r.triggerEvent,
      targetStatus: r.targetStatus,
      slaThresholdMinutes: r.slaThresholdMinutes,
      actionType: r.actionType,
      escalateToRole: r.escalateToRole,
      notifyChannel: r.notifyChannel,
      priority: r.priority,
      active: r.active
    });
  };

  const saveRule = async (e) => {
    e.preventDefault();
    setSavingRule(true);
    try {
      const payload = { ...ruleForm, slaThresholdMinutes: Number(ruleForm.slaThresholdMinutes || 30), priority: Number(ruleForm.priority || 1) };
      if (editingRule === 'new') {
        await api('/api/v1/automation-rules', { method: 'POST', body: payload });
        onToast?.(true, `Đã tạo quy tắc ${payload.code}`);
      } else {
        await api(`/api/v1/automation-rules/${editingRule}`, { method: 'PUT', body: payload });
        onToast?.(true, `Đã cập nhật quy tắc ${payload.code}`);
      }
      setEditingRule(null);
      await loadAll();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast?.(false, err.message);
    } finally {
      setSavingRule(false);
    }
  };

  const toggleRuleActive = async (r) => {
    try {
      await api(`/api/v1/automation-rules/${r.id}`, {
        method: 'PUT',
        body: {
          code: r.code,
          name: r.name,
          description: r.description,
          ruleType: r.ruleType,
          triggerEvent: r.triggerEvent,
          targetStatus: r.targetStatus,
          slaThresholdMinutes: r.slaThresholdMinutes,
          actionType: r.actionType,
          escalateToRole: r.escalateToRole,
          notifyChannel: r.notifyChannel,
          priority: r.priority,
          active: !r.active
        }
      });
      onToast?.(true, `${!r.active ? 'Đã bật' : 'Đã tạm tắt'} quy tắc ${r.code}`);
      await loadAll();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast?.(false, err.message);
    }
  };

  const deleteRule = async (r) => {
    try {
      await api(`/api/v1/automation-rules/${r.id}`, { method: 'DELETE' });
      onToast?.(true, `Đã xóa quy tắc ${r.code}`);
      if (dryRunResult?.ruleId === r.id) setDryRunResult(null);
      await loadAll();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast?.(false, err.message);
    }
  };

  return (
    <Drawer
      title="Chính sách SLA & Quy tắc Tự động hóa Điều phối"
      onClose={onClose}
      footer={
        <>
          <button type="button" className="btn ghost sm" onClick={handleScanSla} disabled={scanning}>
            {scanning ? 'Đang quét SLA...' : 'Quét vi phạm SLA ngay'}
          </button>
          <button type="button" className="btn gray sm" onClick={onClose}>Đóng</button>
        </>
      }
    >
      <div style={{ display: 'grid', gap: 14 }}>
        <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', alignItems: 'center', justifyContent: 'space-between' }}>
          <div className="mb-fp-tabs" style={{ borderBottom: 'none', paddingBottom: 0 }}>
            <button type="button" className={`mb-fp-tab ${tab === 'breaches' ? 'active' : ''}`} onClick={() => setTab('breaches')}>
              Cảnh báo Vi phạm SLA ({escalations.summary?.escalated ?? 0})
            </button>
            <button type="button" className={`mb-fp-tab ${tab === 'rules' ? 'active' : ''}`} onClick={() => setTab('rules')}>
              Quy tắc Tự động hóa ({rules.length})
            </button>
          </div>
          {tab === 'rules' && (
            <button type="button" className="btn sm" onClick={startCreateRule}>+ Thêm quy tắc SLA</button>
          )}
        </div>

        {loading && <div className="muted">Đang tải dữ liệu SLA &amp; Automation...</div>}

        {tab === 'breaches' && (
          <div style={{ display: 'grid', gap: 10 }}>
            <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', alignItems: 'center', justifyContent: 'space-between' }}>
              <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap' }}>
                <span className="badge danger">Đang leo thang: {escalations.summary?.escalated ?? 0}</span>
                <span className="badge success">Đã xác nhận: {escalations.summary?.acknowledged ?? 0}</span>
              </div>
              <select style={{ width: 170 }} value={statusFilter} onChange={(e) => setStatusFilter(e.target.value)}>
                <option value="all">Tất cả trạng thái</option>
                <option value="Escalated">Đang leo thang</option>
                <option value="Acknowledged">Đã xác nhận</option>
              </select>
            </div>

            <div className="table-wrap">
              <table data-no-row-detail="true">
                <thead>
                  <tr>
                    <th>Mã đối tượng</th>
                    <th>Khách hàng</th>
                    <th>Quy tắc SLA</th>
                    <th>Quá hạn</th>
                    <th>Leo thang</th>
                    <th>Thao tác</th>
                  </tr>
                </thead>
                <tbody>
                  {(escalations.items || []).length === 0 && (
                    <tr>
                      <td colSpan={6} className="muted">
                        Chưa có vi phạm SLA nào được ghi nhận. Nhấn "Quét vi phạm SLA ngay" để kiểm tra các lịch quá hạn.
                      </td>
                    </tr>
                  )}
                  {(escalations.items || []).map((item) => (
                    <tr key={item.id}>
                      <td>
                        <div className="mono" style={{ fontWeight: 700 }}>{item.entityCode}</div>
                        <div className="muted" style={{ fontSize: 11 }}>{item.dealerCode} · {item.currentStatus}</div>
                      </td>
                      <td>
                        <div><strong>{item.customerName}</strong></div>
                        <div className="muted mono" style={{ fontSize: 11 }}>{item.phone}</div>
                      </td>
                      <td>
                        <div style={{ fontWeight: 600 }}>{item.ruleCode}</div>
                        <div className="muted" style={{ fontSize: 11 }}>{item.actionTaken}</div>
                      </td>
                      <td className="tnum">
                        <span className="badge danger">{item.overdueMinutes}p / {item.slaThresholdMinutes}p</span>
                      </td>
                      <td>
                        <div>{item.escalateToRole}</div>
                        <span className={`badge ${item.status === 'Escalated' ? 'warning' : 'success'}`}>
                          {item.status === 'Escalated' ? 'Cần xử lý' : 'Đã xác nhận'}
                        </span>
                      </td>
                      <td>
                        <div style={{ display: 'flex', gap: 4, flexWrap: 'wrap' }}>
                          {onOpenDetail && item.entityType === 'Appointment' && (
                            <button type="button" className="btn xs ghost" onClick={() => { onClose(); onOpenDetail(item.entityCode); }}>
                              Mở lịch
                            </button>
                          )}
                          {item.status === 'Escalated' && (
                            <button type="button" className="btn xs success" onClick={() => handleAcknowledge(item.id)}>
                              Xác nhận
                            </button>
                          )}
                        </div>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>
        )}

        {tab === 'rules' && (
          <div style={{ display: 'grid', gap: 12 }}>
            {editingRule !== null && (
              <form onSubmit={saveRule} className="card" style={{ marginBottom: 0, background: '#f8fafc' }}>
                <div className="card-header" style={{ marginBottom: 10 }}>
                  <h4 className="card-title">{editingRule === 'new' ? 'Tạo quy tắc SLA / Tự động hóa mới' : `Chỉnh sửa quy tắc ${ruleForm.code}`}</h4>
                  <button type="button" className="btn xs gray" onClick={() => setEditingRule(null)}>Hủy</button>
                </div>
                <div className="form-grid">
                  <div>
                    <label>Mã quy tắc *</label>
                    <input required value={ruleForm.code} onChange={(e) => setRuleForm((f) => ({ ...f, code: e.target.value }))} disabled={editingRule !== 'new'} />
                  </div>
                  <div>
                    <label>Tên quy tắc *</label>
                    <input required value={ruleForm.name} onChange={(e) => setRuleForm((f) => ({ ...f, name: e.target.value }))} />
                  </div>
                  <div>
                    <label>Loại quy tắc</label>
                    <select value={ruleForm.ruleType} onChange={(e) => setRuleForm((f) => ({ ...f, ruleType: e.target.value }))}>
                      <option value="SlaEscalation">Leo thang vi phạm SLA</option>
                      <option value="NoShowAutoRecover">Tự động phục hồi No-Show</option>
                      <option value="WaitlistAutoFill">Tự động lấp Waitlist</option>
                    </select>
                  </div>
                  <div>
                    <label>Trạng thái mục tiêu</label>
                    <select value={ruleForm.targetStatus} onChange={(e) => setRuleForm((f) => ({ ...f, targetStatus: e.target.value }))}>
                      <option value="Requested">Requested (Chờ xác nhận)</option>
                      <option value="Confirmed">Confirmed (Đã xác nhận, chờ đến)</option>
                      <option value="CheckedIn">CheckedIn (Chờ gán khoang)</option>
                      <option value="Waitlisted">Waitlisted (Đang chờ slot)</option>
                      <option value="NoShow">NoShow</option>
                    </select>
                  </div>
                  <div>
                    <label>Ngưỡng SLA (phút)</label>
                    <input type="number" min="1" value={ruleForm.slaThresholdMinutes} onChange={(e) => setRuleForm((f) => ({ ...f, slaThresholdMinutes: e.target.value }))} />
                  </div>
                  <div>
                    <label>Vai trò nhận leo thang</label>
                    <input value={ruleForm.escalateToRole} onChange={(e) => setRuleForm((f) => ({ ...f, escalateToRole: e.target.value }))} />
                  </div>
                  <div>
                    <label>Hành động thực thi</label>
                    <select value={ruleForm.actionType} onChange={(e) => setRuleForm((f) => ({ ...f, actionType: e.target.value }))}>
                      <option value="EscalateAndNotify">Cảnh báo &amp; Leo thang</option>
                      <option value="SendZnsOffer">Gửi ưu đãi ZNS/SMS</option>
                      <option value="PromoteWaitlist">Đề xuất lấp Waitlist</option>
                    </select>
                  </div>
                  <div>
                    <label>Kênh thông báo</label>
                    <select value={ruleForm.notifyChannel} onChange={(e) => setRuleForm((f) => ({ ...f, notifyChannel: e.target.value }))}>
                      <option value="ZNS+SMS">ZNS + SMS</option>
                      <option value="Zalo+Call">Zalo + Gọi điện</option>
                      <option value="ZNS">Chỉ Zalo ZNS</option>
                    </select>
                  </div>
                  <div style={{ gridColumn: '1 / -1' }}>
                    <label>Mô tả nghiệp vụ</label>
                    <input value={ruleForm.description} onChange={(e) => setRuleForm((f) => ({ ...f, description: e.target.value }))} />
                  </div>
                </div>
                <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 8, marginTop: 10 }}>
                  <button type="submit" className="btn sm" disabled={savingRule}>{savingRule ? 'Đang lưu...' : 'Lưu quy tắc'}</button>
                </div>
              </form>
            )}

            <div style={{ display: 'grid', gap: 10 }}>
              {rules.map((r) => (
                <div key={r.id} className="card" style={{ marginBottom: 0, padding: '12px 14px' }}>
                  <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', gap: 10, flexWrap: 'wrap' }}>
                    <div>
                      <div style={{ display: 'flex', gap: 6, alignItems: 'center', flexWrap: 'wrap' }}>
                        <strong className="mono">{r.code}</strong>
                        <span className={`badge ${r.active ? 'success' : 'secondary'}`}>{r.active ? 'Đang bật' : 'Tạm tắt'}</span>
                        <span className="badge info">{RULE_TYPE_LABEL[r.ruleType] || r.ruleType}</span>
                        <span className="badge warning">SLA {r.slaThresholdMinutes} phút · {r.targetStatus}</span>
                      </div>
                      <div style={{ fontWeight: 700, marginTop: 4 }}>{r.name}</div>
                      {r.description && <div className="muted" style={{ fontSize: 12, marginTop: 2 }}>{r.description}</div>}
                      <div className="muted" style={{ fontSize: 11.5, marginTop: 4 }}>
                        Leo thang: <strong>{r.escalateToRole}</strong> · Kênh: <strong>{r.notifyChannel}</strong> · Đã chạy: <strong>{r.executionCount}</strong> lượt
                        {r.lastRunAt ? ` · Lần cuối: ${fmtDT(r.lastRunAt)}` : ''}
                      </div>
                    </div>
                    <div style={{ display: 'flex', gap: 5, flexWrap: 'wrap' }}>
                      <button
                        type="button"
                        className="btn xs info"
                        disabled={dryRunBusyId === r.id}
                        onClick={() => handleDryRun(r)}
                      >
                        {dryRunBusyId === r.id ? 'Đang thử...' : 'Chạy thử (Dry-Run)'}
                      </button>
                      <button type="button" className="btn xs ghost" onClick={() => startEditRule(r)}>Sửa</button>
                      <button type="button" className="btn xs ghost" onClick={() => toggleRuleActive(r)}>{r.active ? 'Tắt' : 'Bật'}</button>
                      <button type="button" className="btn xs danger" onClick={() => deleteRule(r)}>Xóa</button>
                    </div>
                  </div>
                </div>
              ))}
            </div>

            {dryRunResult && (
              <div className="card" style={{ marginBottom: 0, borderColor: 'var(--info-border)', background: 'var(--info-bg)' }}>
                <div className="card-header" style={{ marginBottom: 8 }}>
                  <div>
                    <h4 className="card-title">Kết quả Chạy thử (Dry-Run) · {dryRunResult.ruleCode}</h4>
                    <div className="muted">
                      Khớp <strong>{dryRunResult.matchedCount}</strong> hồ sơ vượt ngưỡng {dryRunResult.slaThresholdMinutes} phút (không thay đổi dữ liệu thật)
                    </div>
                  </div>
                  <button type="button" className="btn xs gray" onClick={() => setDryRunResult(null)}>Ẩn</button>
                </div>
                <div className="table-wrap">
                  <table data-no-row-detail="true">
                    <thead>
                      <tr>
                        <th>Mã</th>
                        <th>Khách hàng</th>
                        <th>Trạng thái</th>
                        <th>Quá hạn</th>
                        <th>Hành động đề xuất</th>
                      </tr>
                    </thead>
                    <tbody>
                      {(dryRunResult.matches || []).length === 0 && (
                        <tr><td colSpan={5} className="muted">Hiện không có lịch hẹn nào vượt ngưỡng SLA của quy tắc này.</td></tr>
                      )}
                      {(dryRunResult.matches || []).map((m, idx) => (
                        <tr key={`${m.entityCode}-${idx}`}>
                          <td className="mono"><strong>{m.entityCode}</strong></td>
                          <td>{m.customerName} <span className="muted mono">({m.phone})</span></td>
                          <td><span className="badge warning">{m.currentStatus}</span></td>
                          <td className="tnum"><strong>{m.overdueMinutes} phút</strong></td>
                          <td>{m.recommendedAction}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              </div>
            )}
          </div>
        )}
      </div>
    </Drawer>
  );
}
