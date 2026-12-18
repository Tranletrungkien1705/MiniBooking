import React, { useCallback, useEffect, useState } from 'react';
import { api, fmtDT } from '../api';
import { Drawer } from './UiKit';

const RULE_TYPE_LABEL = {
  SlaEscalation: 'Leo thang SLA',
  NoShowAutoRecover: 'Tự động phục hồi No-Show',
  WaitlistAutoFill: 'Tự động lấp Waitlist',
  AutoConfirm: 'Tự động xác nhận'
};

const CONDITION_FIELDS = [
  { value: 'dealerCode', label: 'Chi nhánh (Dealer)' },
  { value: 'channelCode', label: 'Kênh tiếp nhận' },
  { value: 'partsPreCheckStatus', label: 'Trạng thái phụ tùng' },
  { value: 'depositStatus', label: 'Trạng thái tiền cọc' },
  { value: 'serviceType', label: 'Loại dịch vụ' },
  { value: 'overdueMinutes', label: 'Số phút quá hạn' }
];

const CONDITION_OPS = [
  { value: 'eq', label: 'Bằng (=)' },
  { value: 'neq', label: 'Khác (!=)' },
  { value: 'contains', label: 'Chứa từ khóa' },
  { value: 'gte', label: 'Lớn hơn hoặc bằng (>=)' },
  { value: 'lte', label: 'Nhỏ hơn hoặc bằng (<=)' }
];

function parseConditions(conditionJson) {
  if (!conditionJson) return [];
  try {
    const parsed = JSON.parse(conditionJson);
    if (Array.isArray(parsed)) return parsed;
    if (Array.isArray(parsed?.conditions)) return parsed.conditions;
  } catch (err) {
    console.warn('[MiniBooking] parseConditions failed:', err?.message || err);
  }
  return [];
}

export function ConditionActionBuilderDrawer({
  open = false,
  inline = false,
  conditions = [],
  actionConfig,
  onChangeConditions,
  onChangeAction,
  onClose,
  onApply
}) {
  const [localConds, setLocalConds] = useState(conditions);
  const [localAction, setLocalAction] = useState(
    actionConfig || { actionType: 'EscalateAndNotify', escalateToRole: 'Quản đốc Xưởng', notifyChannel: 'ZNS+SMS', slaThresholdMinutes: 30 }
  );

  useEffect(() => {
    setLocalConds(conditions);
  }, [conditions]);

  useEffect(() => {
    if (actionConfig) setLocalAction(actionConfig);
  }, [actionConfig]);

  const addCondition = () => {
    const next = [...localConds, { field: 'dealerCode', op: 'eq', value: 'VN001' }];
    setLocalConds(next);
    onChangeConditions?.(next);
  };

  const updateCondition = (idx, patch) => {
    const next = localConds.map((c, i) => (i === idx ? { ...c, ...patch } : c));
    setLocalConds(next);
    onChangeConditions?.(next);
  };

  const removeCondition = (idx) => {
    const next = localConds.filter((_, i) => i !== idx);
    setLocalConds(next);
    onChangeConditions?.(next);
  };

  const patchAction = (patch) => {
    const next = { ...localAction, ...patch };
    setLocalAction(next);
    onChangeAction?.(next);
  };

  const body = (
    <div style={{ display: 'grid', gap: 12 }}>
      <div className="card" style={{ marginBottom: 0, background: '#f8fafc', padding: 12 }}>
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 8, marginBottom: 8, flexWrap: 'wrap' }}>
          <strong style={{ fontSize: 13 }}>Điều kiện kích hoạt (IF Conditions)</strong>
          <button type="button" className="btn xs ghost" onClick={addCondition}>+ Thêm điều kiện</button>
        </div>
        {localConds.length === 0 ? (
          <div className="muted" style={{ fontSize: 12 }}>
            Chưa có điều kiện lọc bổ sung (áp dụng cho toàn bộ lịch hẹn ở trạng thái mục tiêu vượt ngưỡng SLA).
          </div>
        ) : (
          <div style={{ display: 'grid', gap: 8 }}>
            {localConds.map((c, idx) => (
              <div key={idx} className="form-grid-3" style={{ alignItems: 'center', gap: 8 }}>
                <select value={c.field} onChange={(e) => updateCondition(idx, { field: e.target.value })}>
                  {CONDITION_FIELDS.map((cf) => (
                    <option key={cf.value} value={cf.value}>{cf.label}</option>
                  ))}
                </select>
                <select value={c.op} onChange={(e) => updateCondition(idx, { op: e.target.value })}>
                  {CONDITION_OPS.map((op) => (
                    <option key={op.value} value={op.value}>{op.label}</option>
                  ))}
                </select>
                <div style={{ display: 'flex', gap: 6 }}>
                  <input value={c.value} onChange={(e) => updateCondition(idx, { value: e.target.value })} placeholder="Giá trị..." />
                  <button type="button" className="btn xs danger" onClick={() => removeCondition(idx)}>Xóa</button>
                </div>
              </div>
            ))}
          </div>
        )}
      </div>

      <div className="card" style={{ marginBottom: 0, background: '#f0f9ff', borderColor: 'var(--info-border)', padding: 12 }}>
        <strong style={{ fontSize: 13, display: 'block', marginBottom: 8 }}>Hành động tự động (THEN Actions)</strong>
        <div className="form-grid">
          <div>
            <label>Hành động thực thi</label>
            <select value={localAction.actionType} onChange={(e) => patchAction({ actionType: e.target.value })}>
              <option value="EscalateAndNotify">Cảnh báo &amp; Leo thang</option>
              <option value="SendZnsOffer">Gửi ưu đãi ZNS/SMS</option>
              <option value="PromoteWaitlist">Đề xuất lấp Waitlist</option>
              <option value="AutoAssignRoundRobin">Phân bổ Round-Robin tự động</option>
            </select>
          </div>
          <div>
            <label>Ngưỡng SLA (phút)</label>
            <input
              type="number"
              min="1"
              value={localAction.slaThresholdMinutes}
              onChange={(e) => patchAction({ slaThresholdMinutes: Number(e.target.value || 30) })}
            />
          </div>
          <div>
            <label>Vai trò nhận leo thang</label>
            <input value={localAction.escalateToRole} onChange={(e) => patchAction({ escalateToRole: e.target.value })} />
          </div>
          <div>
            <label>Kênh thông báo</label>
            <select value={localAction.notifyChannel} onChange={(e) => patchAction({ notifyChannel: e.target.value })}>
              <option value="ZNS+SMS">ZNS + SMS</option>
              <option value="Zalo+Call">Zalo + Gọi điện</option>
              <option value="ZNS">Chỉ Zalo ZNS</option>
              <option value="Call+SMS">Gọi trực tiếp + SMS</option>
            </select>
          </div>
        </div>
      </div>
    </div>
  );

  if (inline) return body;
  if (!open) return null;

  return (
    <Drawer
      title="Trình dựng Điều kiện &amp; Hành động Tự động hóa (Condition / Action Builder)"
      onClose={onClose}
      footer={
        <>
          <button type="button" className="btn gray sm" onClick={onClose}>Đóng</button>
          <button
            type="button"
            className="btn sm"
            onClick={() => {
              onApply?.(localConds, localAction);
              onClose?.();
            }}
          >
            Áp dụng cấu hình
          </button>
        </>
      }
    >
      {body}
    </Drawer>
  );
}

export function EscalationPolicy({ policyId, policyCode, onToast, onChanged }) {
  const [loading, setLoading] = useState(false);
  const [detail, setDetail] = useState(null);
  const [newStep, setNewStep] = useState({ afterMinutes: 45, escalateToRole: 'Giám đốc Xưởng', notifyChannel: 'Call+SMS', note: '' });
  const [savingStep, setSavingStep] = useState(false);
  const [triggering, setTriggering] = useState(false);

  const loadDetail = useCallback(async () => {
    if (!policyId) return;
    setLoading(true);
    try {
      const res = await api(`/api/v1/sla-policies/${policyId}/escalations`);
      setDetail(res);
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') onToast?.(false, e.message);
    } finally {
      setLoading(false);
    }
  }, [policyId, onToast]);

  useEffect(() => {
    loadDetail();
  }, [loadDetail]);

  if (!policyId) return null;

  const handleAddStep = async (e) => {
    e.preventDefault();
    setSavingStep(true);
    try {
      const res = await api(`/api/v1/sla-policies/${policyId}/escalations`, {
        method: 'POST',
        body: {
          afterMinutes: Number(newStep.afterMinutes || 45),
          escalateToRole: newStep.escalateToRole,
          notifyChannel: newStep.notifyChannel,
          note: newStep.note || `Leo thang sau ${newStep.afterMinutes} phút`
        }
      });
      setDetail(res.detail || detail);
      setNewStep((s) => ({ ...s, note: '' }));
      onToast?.(true, `Đã cập nhật bậc leo thang cho chính sách ${policyCode || policyId}`);
      onChanged?.();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast?.(false, err.message);
    } finally {
      setSavingStep(false);
    }
  };

  const handleTriggerPolicyScan = async () => {
    setTriggering(true);
    try {
      const res = await api(`/api/v1/sla-policies/${policyId}/escalations`, {
        method: 'POST',
        body: { triggerScan: true }
      });
      setDetail(res.detail || detail);
      onToast?.(true, `Đã quét chính sách ${policyCode}: tạo mới ${res.createdCount ?? 0} cảnh báo leo thang.`);
      onChanged?.();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast?.(false, err.message);
    } finally {
      setTriggering(false);
    }
  };

  const levels = detail?.escalationLevels || [];
  const logs = detail?.escalations || [];

  return (
    <div className="card" style={{ marginBottom: 0, borderColor: 'var(--brand-border)', background: '#fff' }}>
      <div className="card-header" style={{ marginBottom: 10 }}>
        <div>
          <h4 className="card-title">Chính sách Leo thang Đa cấp (Escalation Policy) · {detail?.policy?.code || policyCode}</h4>
          <div className="muted" style={{ fontSize: 12 }}>{detail?.policy?.name}</div>
        </div>
        <button type="button" className="btn xs info" onClick={handleTriggerPolicyScan} disabled={triggering || loading}>
          {triggering ? 'Đang quét...' : 'Kích hoạt quét chính sách này'}
        </button>
      </div>

      {loading && <div className="muted">Đang tải cấu hình bậc leo thang...</div>}

      {!loading && (
        <div style={{ display: 'grid', gap: 12 }}>
          <div style={{ display: 'grid', gap: 6 }}>
            <strong style={{ fontSize: 12.5 }}>Chuỗi bậc leo thang (Escalation Tiers)</strong>
            {levels.map((lv) => (
              <div
                key={lv.level}
                style={{
                  display: 'flex',
                  justifyContent: 'space-between',
                  alignItems: 'center',
                  gap: 8,
                  flexWrap: 'wrap',
                  padding: '8px 10px',
                  border: '1px solid var(--border)',
                  borderRadius: 8,
                  background: '#f8fafc'
                }}
              >
                <div style={{ display: 'flex', gap: 6, alignItems: 'center', flexWrap: 'wrap' }}>
                  <span className="badge purple">Cấp {lv.level}</span>
                  <strong>Quá {lv.afterMinutes} phút</strong>
                  <span>→ {lv.escalateToRole}</span>
                  <span className="badge info">{lv.notifyChannel}</span>
                </div>
                {lv.note && <span className="muted" style={{ fontSize: 11.5 }}>{lv.note}</span>}
              </div>
            ))}
          </div>

          <form onSubmit={handleAddStep} className="form-grid" style={{ padding: 10, border: '1px dashed var(--border-strong)', borderRadius: 8 }}>
            <div>
              <label>Thêm bậc mới · Quá hạn (phút)</label>
              <input type="number" min="1" value={newStep.afterMinutes} onChange={(e) => setNewStep((s) => ({ ...s, afterMinutes: e.target.value }))} />
            </div>
            <div>
              <label>Vai trò nhận leo thang</label>
              <input required value={newStep.escalateToRole} onChange={(e) => setNewStep((s) => ({ ...s, escalateToRole: e.target.value }))} />
            </div>
            <div>
              <label>Kênh thông báo</label>
              <select value={newStep.notifyChannel} onChange={(e) => setNewStep((s) => ({ ...s, notifyChannel: e.target.value }))}>
                <option value="ZNS+SMS">ZNS + SMS</option>
                <option value="Call+SMS">Gọi trực tiếp + SMS</option>
                <option value="Zalo+Call">Zalo + Gọi điện</option>
              </select>
            </div>
            <div style={{ display: 'flex', alignItems: 'flex-end', gap: 6 }}>
              <input value={newStep.note} onChange={(e) => setNewStep((s) => ({ ...s, note: e.target.value }))} placeholder="Ghi chú bậc leo thang..." />
              <button type="submit" className="btn sm" disabled={savingStep}>{savingStep ? 'Đang lưu...' : '+ Thêm bậc'}</button>
            </div>
          </form>

          <div className="table-wrap">
            <table data-no-row-detail="true">
              <thead>
                <tr>
                  <th>Lịch hẹn</th>
                  <th>Khách hàng</th>
                  <th>Quá hạn</th>
                  <th>Cấp nhận</th>
                  <th>Trạng thái</th>
                </tr>
              </thead>
              <tbody>
                {logs.length === 0 && (
                  <tr><td colSpan={5} className="muted">Chưa có cảnh báo nào phát sinh từ chính sách này.</td></tr>
                )}
                {logs.map((l) => (
                  <tr key={l.id}>
                    <td className="mono"><strong>{l.entityCode}</strong></td>
                    <td>{l.customerName}</td>
                    <td className="tnum"><span className="badge danger">{l.overdueMinutes}p / {l.slaThresholdMinutes}p</span></td>
                    <td>{l.escalateToRole}</td>
                    <td><span className={`badge ${l.status === 'Escalated' ? 'warning' : 'success'}`}>{l.status}</span></td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}
    </div>
  );
}

export function RuleBuilder({ editingRule, initialForm, onCancel, onSaved, onToast }) {
  const [form, setForm] = useState(initialForm);
  const [conditions, setConditions] = useState(() => parseConditions(initialForm?.conditionJson));
  const [builderDrawerOpen, setBuilderDrawerOpen] = useState(false);
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    setForm(initialForm);
    setConditions(parseConditions(initialForm?.conditionJson));
  }, [initialForm]);

  const handleSubmit = async (e) => {
    e.preventDefault();
    setSaving(true);
    try {
      const payload = {
        ...form,
        conditionJson: JSON.stringify({ conditions }),
        slaThresholdMinutes: Number(form.slaThresholdMinutes || 30),
        priority: Number(form.priority || 1)
      };
      if (editingRule === 'new') {
        await api('/api/v1/escalation-rules', { method: 'POST', body: payload });
        onToast?.(true, `Đã tạo quy tắc ${payload.code}`);
      } else {
        await api(`/api/v1/escalation-rules/${editingRule}`, { method: 'PUT', body: payload });
        onToast?.(true, `Đã cập nhật quy tắc ${payload.code}`);
      }
      onSaved?.();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast?.(false, err.message);
    } finally {
      setSaving(false);
    }
  };

  return (
    <form onSubmit={handleSubmit} className="card" style={{ marginBottom: 0, background: '#f8fafc' }}>
      <div className="card-header" style={{ marginBottom: 10 }}>
        <h4 className="card-title">{editingRule === 'new' ? 'Tạo quy tắc SLA / Tự động hóa mới' : `Chỉnh sửa quy tắc ${form.code}`}</h4>
        <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap' }}>
          <button type="button" className="btn xs info" onClick={() => setBuilderDrawerOpen(true)}>
            Mở Builder nâng cao
          </button>
          <button type="button" className="btn xs gray" onClick={onCancel}>Hủy</button>
        </div>
      </div>
      <div className="form-grid" style={{ marginBottom: 10 }}>
        <div>
          <label>Mã quy tắc *</label>
          <input required value={form.code} onChange={(e) => setForm((f) => ({ ...f, code: e.target.value }))} disabled={editingRule !== 'new'} />
        </div>
        <div>
          <label>Tên quy tắc *</label>
          <input required value={form.name} onChange={(e) => setForm((f) => ({ ...f, name: e.target.value }))} />
        </div>
        <div>
          <label>Loại quy tắc</label>
          <select value={form.ruleType} onChange={(e) => setForm((f) => ({ ...f, ruleType: e.target.value }))}>
            <option value="SlaEscalation">Leo thang vi phạm SLA</option>
            <option value="NoShowAutoRecover">Tự động phục hồi No-Show</option>
            <option value="WaitlistAutoFill">Tự động lấp Waitlist</option>
          </select>
        </div>
        <div>
          <label>Trạng thái mục tiêu</label>
          <select value={form.targetStatus} onChange={(e) => setForm((f) => ({ ...f, targetStatus: e.target.value }))}>
            <option value="Requested">Requested (Chờ xác nhận)</option>
            <option value="Confirmed">Confirmed (Đã xác nhận, chờ đến)</option>
            <option value="CheckedIn">CheckedIn (Chờ gán khoang)</option>
            <option value="Waitlisted">Waitlisted (Đang chờ slot)</option>
            <option value="NoShow">NoShow</option>
          </select>
        </div>
        <div style={{ gridColumn: '1 / -1' }}>
          <label>Mô tả nghiệp vụ</label>
          <input value={form.description} onChange={(e) => setForm((f) => ({ ...f, description: e.target.value }))} />
        </div>
      </div>

      <ConditionActionBuilderDrawer
        inline
        conditions={conditions}
        actionConfig={{
          actionType: form.actionType,
          escalateToRole: form.escalateToRole,
          notifyChannel: form.notifyChannel,
          slaThresholdMinutes: form.slaThresholdMinutes
        }}
        onChangeConditions={setConditions}
        onChangeAction={(act) => setForm((f) => ({ ...f, ...act }))}
      />

      <ConditionActionBuilderDrawer
        open={builderDrawerOpen}
        conditions={conditions}
        actionConfig={{
          actionType: form.actionType,
          escalateToRole: form.escalateToRole,
          notifyChannel: form.notifyChannel,
          slaThresholdMinutes: form.slaThresholdMinutes
        }}
        onClose={() => setBuilderDrawerOpen(false)}
        onApply={(newConds, newAct) => {
          setConditions(newConds);
          setForm((f) => ({ ...f, ...newAct }));
        }}
      />

      <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 8, marginTop: 10 }}>
        <button type="submit" className="btn sm" disabled={saving}>{saving ? 'Đang lưu...' : 'Lưu quy tắc'}</button>
      </div>
    </form>
  );
}

export function AutomationRule({ rule, dryRunBusyId, selectedPolicyId, onDryRun, onEdit, onToggleActive, onDelete, onSelectPolicy }) {
  const conds = parseConditions(rule.conditionJson);
  const isPolicySelected = selectedPolicyId === rule.id;

  return (
    <div className="card" style={{ marginBottom: 0, padding: '12px 14px', borderColor: isPolicySelected ? 'var(--brand)' : undefined }}>
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', gap: 10, flexWrap: 'wrap' }}>
        <div style={{ flex: 1, minWidth: 220 }}>
          <div style={{ display: 'flex', gap: 6, alignItems: 'center', flexWrap: 'wrap' }}>
            <strong className="mono">{rule.code}</strong>
            <span className={`badge ${rule.active ? 'success' : 'secondary'}`}>{rule.active ? 'Đang bật' : 'Tạm tắt'}</span>
            <span className="badge info">{RULE_TYPE_LABEL[rule.ruleType] || rule.ruleType}</span>
            <span className="badge warning">SLA {rule.slaThresholdMinutes} phút · {rule.targetStatus}</span>
          </div>
          <div style={{ fontWeight: 700, marginTop: 4 }}>{rule.name}</div>
          {rule.description && <div className="muted" style={{ fontSize: 12, marginTop: 2 }}>{rule.description}</div>}
          {conds.length > 0 && (
            <div style={{ display: 'flex', gap: 4, flexWrap: 'wrap', marginTop: 4 }}>
              {conds.map((c, i) => (
                <span key={i} className="badge secondary">{c.field} {c.op} {c.value}</span>
              ))}
            </div>
          )}
          <div className="muted" style={{ fontSize: 11.5, marginTop: 4 }}>
            Leo thang: <strong>{rule.escalateToRole}</strong> · Kênh: <strong>{rule.notifyChannel}</strong> · Đã chạy: <strong>{rule.executionCount}</strong> lượt
            {rule.lastRunAt ? ` · Lần cuối: ${fmtDT(rule.lastRunAt)}` : ''}
          </div>
        </div>
        <div style={{ display: 'flex', gap: 5, flexWrap: 'wrap' }}>
          <button
            type="button"
            className={`btn xs ${isPolicySelected ? '' : 'ghost'}`}
            onClick={() => onSelectPolicy(rule)}
          >
            Chính sách leo thang
          </button>
          <button
            type="button"
            className="btn xs info"
            disabled={dryRunBusyId === rule.id}
            onClick={() => onDryRun(rule)}
          >
            {dryRunBusyId === rule.id ? 'Đang thử...' : 'Chạy thử (Dry-Run)'}
          </button>
          <button type="button" className="btn xs ghost" onClick={() => onEdit(rule)}>Sửa</button>
          <button type="button" className="btn xs ghost" onClick={() => onToggleActive(rule)}>{rule.active ? 'Tắt' : 'Bật'}</button>
          <button type="button" className="btn xs danger" onClick={() => onDelete(rule)}>Xóa</button>
        </div>
      </div>
    </div>
  );
}

export default function SlaAutomationDrawer({ open, onClose, onToast, onOpenDetail }) {
  const [tab, setTab] = useState('breaches'); // 'breaches' | 'rules'
  const [loading, setLoading] = useState(false);
  const [rules, setRules] = useState([]);
  const [escalations, setEscalations] = useState({ items: [], summary: { escalated: 0, acknowledged: 0, resolved: 0 } });
  const [statusFilter, setStatusFilter] = useState('all');
  const [scanning, setScanning] = useState(false);
  const [dryRunResult, setDryRunResult] = useState(null);
  const [dryRunBusyId, setDryRunBusyId] = useState(null);
  const [selectedPolicy, setSelectedPolicy] = useState(null);

  const [editingRule, setEditingRule] = useState(null);
  const [ruleForm, setRuleForm] = useState({
    code: '',
    name: '',
    description: '',
    ruleType: 'SlaEscalation',
    triggerEvent: 'SlaBreach',
    targetStatus: 'Requested',
    slaThresholdMinutes: 30,
    conditionJson: '{}',
    actionType: 'EscalateAndNotify',
    escalateToRole: 'Quản đốc Xưởng',
    notifyChannel: 'ZNS+SMS',
    priority: 1,
    active: true
  });

  const loadAll = useCallback(async () => {
    if (!open) return;
    setLoading(true);
    try {
      const qs = statusFilter !== 'all' ? `?status=${encodeURIComponent(statusFilter)}` : '';
      const [rulesRes, slaRes] = await Promise.all([
        api('/api/v1/escalation-rules'),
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
      const res = await api(`/api/v1/escalation-rules/${rule.id}/dry-run`, { method: 'POST', body: {} });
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
      conditionJson: '{}',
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
      conditionJson: r.conditionJson || '{}',
      actionType: r.actionType,
      escalateToRole: r.escalateToRole,
      notifyChannel: r.notifyChannel,
      priority: r.priority,
      active: r.active
    });
  };

  const toggleRuleActive = async (r) => {
    try {
      await api(`/api/v1/escalation-rules/${r.id}`, {
        method: 'PUT',
        body: {
          code: r.code,
          name: r.name,
          description: r.description,
          ruleType: r.ruleType,
          triggerEvent: r.triggerEvent,
          targetStatus: r.targetStatus,
          slaThresholdMinutes: r.slaThresholdMinutes,
          conditionJson: r.conditionJson,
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
      await api(`/api/v1/escalation-rules/${r.id}`, { method: 'DELETE' });
      onToast?.(true, `Đã xóa quy tắc ${r.code}`);
      if (dryRunResult?.ruleId === r.id) setDryRunResult(null);
      if (selectedPolicy?.id === r.id) setSelectedPolicy(null);
      await loadAll();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast?.(false, err.message);
    }
  };

  return (
    <Drawer
      title="Chính sách SLA &amp; Quy tắc Tự động hóa Điều phối"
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
                        Chưa có vi phạm SLA nào được ghi nhận. Nhấn &quot;Quét vi phạm SLA ngay&quot; để kiểm tra các lịch quá hạn.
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
              <RuleBuilder
                editingRule={editingRule}
                initialForm={ruleForm}
                onCancel={() => setEditingRule(null)}
                onSaved={async () => {
                  setEditingRule(null);
                  await loadAll();
                }}
                onToast={onToast}
              />
            )}

            <div style={{ display: 'grid', gap: 10 }}>
              {rules.map((r) => (
                <AutomationRule
                  key={r.id}
                  rule={r}
                  dryRunBusyId={dryRunBusyId}
                  selectedPolicyId={selectedPolicy?.id}
                  onDryRun={handleDryRun}
                  onEdit={startEditRule}
                  onToggleActive={toggleRuleActive}
                  onDelete={deleteRule}
                  onSelectPolicy={(rule) => setSelectedPolicy((cur) => (cur?.id === rule.id ? null : rule))}
                />
              ))}
            </div>

            {selectedPolicy && (
              <EscalationPolicy
                policyId={selectedPolicy.id}
                policyCode={selectedPolicy.code}
                onToast={onToast}
                onChanged={loadAll}
              />
            )}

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
