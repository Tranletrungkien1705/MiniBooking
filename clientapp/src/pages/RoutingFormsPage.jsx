import React, { useCallback, useEffect, useMemo, useState } from 'react';
import { api, exportTable } from '../api';
import { Icon, Modal } from '../components/UiKit';
import { useVinaPageExport, VinaKpiStrip, VinaListToolbar } from '../vinacore-ui';

const STRATEGY_LABEL = {
  WeightedRoundRobin: 'Weighted Round-Robin (Theo trọng số)',
  LeastLoad: 'Ít việc nhất (Least Load)',
  SkillMatch: 'Khớp kỹ năng & Khoang'
};

export default function RoutingFormsPage({ onToast, refreshKey }) {
  const [tab, setTab] = useState('forms'); // 'forms' | 'pools'
  const [forms, setForms] = useState([]);
  const [pools, setPools] = useState([]);
  const [loading, setLoading] = useState(true);
  const [q, setQ] = useState('');

  // Form Builder Modal
  const [formModal, setFormModal] = useState(null); // null | 'new' | formObj
  const [formDraft, setFormDraft] = useState({
    code: '',
    name: '',
    description: '',
    channelCode: 'Portal',
    defaultDealerCode: 'VN001',
    defaultPolicyCode: 'POOL-VN001-ALL',
    active: true,
    questions: [],
    rules: []
  });

  // Evaluate Simulator Modal
  const [evalTarget, setEvalTarget] = useState(null);
  const [evalAnswers, setEvalAnswers] = useState({});
  const [evalPreferredAt, setEvalPreferredAt] = useState(() => {
    const d = new Date(Date.now() + 86400000);
    d.setHours(9, 0, 0, 0);
    return new Date(d.getTime() - d.getTimezoneOffset() * 60000).toISOString().slice(0, 16);
  });
  const [evalCommit, setEvalCommit] = useState(false);
  const [evalResult, setEvalResult] = useState(null);
  const [evalBusy, setEvalBusy] = useState(false);

  // Round-Robin Pool Modal
  const [poolModal, setPoolModal] = useState(null); // null | 'new' | poolObj
  const [poolDraft, setPoolDraft] = useState({
    code: '',
    name: '',
    dealerCode: 'VN001',
    targetType: 'AdvisorAndBay',
    strategy: 'WeightedRoundRobin',
    respectBufferMinutes: true,
    defaultBufferMinutes: 15,
    maxConcurrentLoad: 4,
    active: true,
    weights: []
  });

  // Round-Robin Next Picker Tester
  const [rrTest, setRrTest] = useState({
    policyCode: '',
    dealerCode: 'VN001',
    serviceCode: 'BD-10K',
    preferredAt: (() => {
      const d = new Date(Date.now() + 86400000);
      d.setHours(10, 0, 0, 0);
      return new Date(d.getTime() - d.getTimezoneOffset() * 60000).toISOString().slice(0, 16);
    })(),
    commitCursor: true
  });
  const [rrResult, setRrResult] = useState(null);
  const [rrBusy, setRrBusy] = useState(false);

  const loadAll = useCallback(async () => {
    setLoading(true);
    try {
      const [fRes, pRes] = await Promise.all([
        api(`/api/v1/routing-forms${q ? `?q=${encodeURIComponent(q)}` : ''}`),
        api('/api/v1/assignment-policies')
      ]);
      setForms(fRes.items || []);
      setPools(pRes.items || []);
      if (!rrTest.policyCode && (pRes.items || []).length > 0) {
        setRrTest((prev) => ({ ...prev, policyCode: pRes.items[0].code }));
      }
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED' && onToast) onToast(false, e.message);
    } finally {
      setLoading(false);
    }
  }, [q, onToast]);

  useEffect(() => {
    loadAll();
  }, [loadAll, refreshKey]);

  useVinaPageExport(
    tab === 'forms'
      ? {
          title: 'Biểu mẫu Phân luồng Tiền kiểm (Routing Forms)',
          onExportExcel: () =>
            exportTable(
              'xlsx',
              'Biểu mẫu Phân luồng Tiền kiểm',
              ['Mã mẫu', 'Tên biểu mẫu', 'Kênh', 'Chi nhánh mặc định', 'Pool mặc định', 'Số câu hỏi', 'Số luật', 'Lượt đánh giá', 'Trạng thái'],
              forms.map((f) => [
                f.code, f.name, f.channelCode, f.defaultDealerCode, f.defaultPolicyCode || '—',
                (f.questions || []).length, (f.rules || []).length, f.submissionCount, f.active ? 'Đang bật' : 'Tạm tắt'
              ]),
              'minibooking-routing-forms'
            ),
          onExportPdf: () =>
            exportTable(
              'pdf',
              'BIỂU MẪU PHÂN LUỒNG TIỀN KIỂM',
              ['Mã mẫu', 'Tên biểu mẫu', 'Kênh', 'Pool mặc định', 'Số luật', 'Lượt đánh giá'],
              forms.map((f) => [
                f.code, f.name, f.channelCode, f.defaultPolicyCode || '—',
                String((f.rules || []).length), String(f.submissionCount)
              ]),
              'minibooking-routing-forms'
            )
        }
      : {
          title: 'Chính sách Phân bổ Weighted Round-Robin',
          onExportExcel: () =>
            exportTable(
              'xlsx',
              'Chính sách Phân bổ Weighted Round-Robin',
              ['Mã Pool', 'Tên chính sách', 'Chi nhánh', 'Chiến lược', 'Buffer (phút)', 'Tải tối đa', 'Con trỏ', 'Đã phân bổ', 'Trạng thái'],
              pools.map((p) => [
                p.code, p.name, p.dealerCode, p.strategy, p.defaultBufferMinutes, p.maxConcurrentLoad,
                p.cursorIndex, p.totalAssignedCount, p.active ? 'Đang bật' : 'Tạm tắt'
              ]),
              'minibooking-weighted-round-robin'
            ),
          onExportPdf: () =>
            exportTable(
              'pdf',
              'CHÍNH SÁCH PHÂN BỔ WEIGHTED ROUND-ROBIN',
              ['Mã Pool', 'Tên chính sách', 'Chi nhánh', 'Chiến lược', 'Buffer', 'Đã phân bổ'],
              pools.map((p) => [
                p.code, p.name, p.dealerCode, p.strategy, `${p.defaultBufferMinutes}p`, String(p.totalAssignedCount)
              ]),
              'minibooking-weighted-round-robin'
            )
        },
    [tab, forms, pools]
  );

  const kpis = useMemo(() => [
    {
      key: 'forms',
      label: 'Biểu mẫu phân luồng',
      value: forms.length,
      tone: 'brand',
      delta: `${forms.filter((f) => f.active).length} đang bật`,
      deltaType: 'up',
      subtext: 'Pre-Qualification Routing',
      onClick: () => setTab('forms')
    },
    {
      key: 'evals',
      label: 'Tổng lượt sàng lọc & định tuyến',
      value: forms.reduce((acc, f) => acc + (f.submissionCount || 0), 0),
      tone: 'info',
      subtext: 'Tự động khớp dịch vụ & khoang'
    },
    {
      key: 'pools',
      label: 'Pool Weighted Round-Robin',
      value: pools.length,
      tone: 'purple',
      delta: `${pools.filter((p) => p.active).length} hoạt động`,
      deltaType: 'up',
      subtext: 'Cân bằng tải có Buffer',
      onClick: () => setTab('pools')
    },
    {
      key: 'assigned',
      label: 'Lượt gán tự động Round-Robin',
      value: pools.reduce((acc, p) => acc + (p.totalAssignedCount || 0), 0),
      tone: 'success',
      subtext: 'CVDV · Khoang · KTV'
    }
  ], [forms, pools]);

  // ---- Routing Form Builder Handlers ----
  const openNewForm = () => {
    setFormModal('new');
    setFormDraft({
      code: `RF-CUSTOM-${String(forms.length + 1).padStart(2, '0')}`,
      name: 'Biểu mẫu sàng lọc đặt lịch mới',
      description: 'Định tuyến khách hàng theo dòng xe và triệu chứng thực tế',
      channelCode: 'Portal',
      defaultDealerCode: 'VN001',
      defaultPolicyCode: pools[0]?.code || 'POOL-VN001-ALL',
      active: true,
      questions: [
        { key: 'fuelType', label: 'Loại nhiên liệu', type: 'select', options: ['Xăng', 'Dầu', 'Hybrid', 'EV'], required: true },
        { key: 'odometerKm', label: 'Số ODO (km)', type: 'number', options: [], required: true }
      ],
      rules: [
        {
          id: `r-${Date.now()}`,
          name: 'Xe EV -> Pool Chuyên gia EV',
          priority: 1,
          conditions: [{ field: 'fuelType', op: 'eq', value: 'EV' }],
          targetDealerCode: 'VN001',
          targetBayGroup: 'EV',
          targetBayType: 'Điện & Chẩn đoán',
          targetServiceCode: 'EV-CHECK',
          assignmentPolicyCode: pools.find((p) => p.code.includes('EV'))?.code || pools[0]?.code || 'POOL-VN001-ALL',
          estimatedMinutes: 60,
          autoConfirm: true
        }
      ]
    });
  };

  const openEditForm = (f) => {
    setFormModal(f);
    setFormDraft({
      code: f.code,
      name: f.name,
      description: f.description || '',
      channelCode: f.channelCode || 'Portal',
      defaultDealerCode: f.defaultDealerCode || 'VN001',
      defaultPolicyCode: f.defaultPolicyCode || '',
      active: f.active,
      questions: (f.questions || []).map((qn) => ({ ...qn, options: qn.options || [] })),
      rules: (f.rules || []).map((rl) => ({ ...rl, conditions: rl.conditions || [{ field: 'fuelType', op: 'eq', value: 'EV' }] }))
    });
  };

  const saveForm = async (e) => {
    e.preventDefault();
    try {
      const payload = {
        ...formDraft,
        questions: formDraft.questions.map((qn) => ({
          ...qn,
          options: Array.isArray(qn.options)
            ? qn.options
            : String(qn.options || '').split(',').map((s) => s.trim()).filter(Boolean)
        })),
        rules: formDraft.rules.map((rl, idx) => ({
          ...rl,
          priority: Number(rl.priority || idx + 1),
          estimatedMinutes: Number(rl.estimatedMinutes || 60)
        }))
      };
      if (formModal === 'new') {
        await api('/api/v1/routing-forms', { method: 'POST', body: payload });
        onToast?.(true, `Đã tạo biểu mẫu ${payload.code}`);
      } else {
        await api(`/api/v1/routing-forms/${formModal.id}`, { method: 'PUT', body: payload });
        onToast?.(true, `Đã cập nhật biểu mẫu ${payload.code}`);
      }
      setFormModal(null);
      await loadAll();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast?.(false, err.message);
    }
  };

  const deleteForm = async (f) => {
    try {
      await api(`/api/v1/routing-forms/${f.id}`, { method: 'DELETE' });
      onToast?.(true, `Đã xóa biểu mẫu ${f.code}`);
      await loadAll();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast?.(false, err.message);
    }
  };

  // ---- Evaluate Simulator ----
  const openEvaluator = (f) => {
    setEvalTarget(f);
    setEvalResult(null);
    const initial = {};
    for (const qn of f.questions || []) {
      initial[qn.key] = qn.type === 'number' ? '40000' : (qn.options?.[0] || '');
    }
    setEvalAnswers(initial);
  };

  const runEvaluate = async (e) => {
    e.preventDefault();
    if (!evalTarget) return;
    setEvalBusy(true);
    try {
      const res = await api(`/api/v1/routing-forms/${evalTarget.id}/evaluate`, {
        method: 'POST',
        body: {
          answers: evalAnswers,
          preferredAt: evalPreferredAt,
          commitAssignment: evalCommit
        }
      });
      setEvalResult(res);
      onToast?.(true, `Đánh giá ${evalTarget.code} thành công (${res.matched ? 'Khớp luật ưu tiên' : 'Luồng mặc định'}).`);
      await loadAll();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast?.(false, err.message);
    } finally {
      setEvalBusy(false);
    }
  };

  // ---- Pool Config Handlers ----
  const openNewPool = () => {
    setPoolModal('new');
    setPoolDraft({
      code: `POOL-VN001-${String(pools.length + 1).padStart(2, '0')}`,
      name: 'Pool Weighted Round-Robin mới',
      dealerCode: 'VN001',
      targetType: 'AdvisorAndBay',
      strategy: 'WeightedRoundRobin',
      respectBufferMinutes: true,
      defaultBufferMinutes: 15,
      maxConcurrentLoad: 4,
      active: true,
      weights: [
        { memberCode: 'CVDV-01', memberName: 'CVDV Lê Thị Hương', memberType: 'Advisor', weight: 3, bayCode: 'KHOANG-01', engineerCode: 'KTV-01', engineerName: 'Nguyễn Văn Hùng', bayGroup: 'EM', skillTag: 'Bảo dưỡng nhanh', maxLoad: 4, active: true },
        { memberCode: 'CVDV-02', memberName: 'CVDV Phạm Thanh', memberType: 'Advisor', weight: 2, bayCode: 'KHOANG-02', engineerCode: 'KTV-02', engineerName: 'Trần Minh Tuấn', bayGroup: 'SCC', skillTag: 'Máy gầm', maxLoad: 4, active: true }
      ]
    });
  };

  const openEditPool = (p) => {
    setPoolModal(p);
    setPoolDraft({
      code: p.code,
      name: p.name,
      dealerCode: p.dealerCode,
      targetType: p.targetType,
      strategy: p.strategy,
      respectBufferMinutes: p.respectBufferMinutes,
      defaultBufferMinutes: p.defaultBufferMinutes,
      maxConcurrentLoad: p.maxConcurrentLoad,
      active: p.active,
      weights: (p.weights || []).map((w) => ({ ...w }))
    });
  };

  const savePool = async (e) => {
    e.preventDefault();
    try {
      const payload = {
        ...poolDraft,
        defaultBufferMinutes: Number(poolDraft.defaultBufferMinutes || 15),
        maxConcurrentLoad: Number(poolDraft.maxConcurrentLoad || 4),
        weights: poolDraft.weights.map((w) => ({ ...w, weight: Number(w.weight || 1), maxLoad: Number(w.maxLoad || 4) }))
      };
      if (poolModal === 'new') {
        await api('/api/v1/assignment-policies', { method: 'POST', body: payload });
        onToast?.(true, `Đã tạo chính sách ${payload.code}`);
      } else {
        await api(`/api/v1/assignment-policies/${poolModal.id}`, { method: 'PUT', body: payload });
        onToast?.(true, `Đã cập nhật chính sách ${payload.code}`);
      }
      setPoolModal(null);
      await loadAll();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast?.(false, err.message);
    }
  };

  const runRoundRobinNext = async (e) => {
    e.preventDefault();
    setRrBusy(true);
    try {
      const res = await api('/api/v1/assignments/round-robin/next', {
        method: 'POST',
        body: rrTest
      });
      setRrResult(res);
      onToast?.(true, `Round-Robin chọn: ${res.selectedAdvisorName || '—'} · ${res.selectedBayCode || '—'}`);
      await loadAll();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') onToast?.(false, err.message);
    } finally {
      setRrBusy(false);
    }
  };

  return (
    <div style={{ display: 'grid', gap: 14 }}>
      <VinaKpiStrip items={kpis} loading={loading && forms.length === 0} />

      <VinaListToolbar
        searchValue={q}
        onSearchChange={setQ}
        searchPlaceholder="Tìm mã biểu mẫu, tên biểu mẫu phân luồng..."
        viewMode={tab}
        viewModes={[
          { key: 'forms', label: `Biểu mẫu Phân luồng (${forms.length})` },
          { key: 'pools', label: `Weighted Round-Robin (${pools.length})` }
        ]}
        onViewModeChange={setTab}
        primaryAction={{
          label: tab === 'forms' ? 'Tạo Biểu mẫu Phân luồng' : 'Tạo Pool Round-Robin',
          onClick: tab === 'forms' ? openNewForm : openNewPool
        }}
      />

      {tab === 'forms' && (
        <div className="card">
          <div className="card-header">
            <div>
              <h3 className="card-title">Trình dựng Biểu mẫu Sàng lọc &amp; Phân luồng Tiền kiểm (RoutingFormBuilder)</h3>
              <div className="muted">Thu thập nhu cầu khách hàng (Dòng xe EV/Xăng, ODO, Triệu chứng) → Tự động gán Gói dịch vụ, Khoang &amp; Cố vấn Round-Robin</div>
            </div>
            <button type="button" className="btn sm" onClick={openNewForm}>
              <Icon name="plus" size={14} /> Tạo biểu mẫu
            </button>
          </div>

          <div className="table-wrap" data-no-row-detail="true">
            <table>
              <thead>
                <tr>
                  <th>Mã &amp; Tên biểu mẫu</th>
                  <th>Kênh / Chi nhánh</th>
                  <th>Câu hỏi tiền kiểm</th>
                  <th>Luật định tuyến &amp; Pool</th>
                  <th>Lượt đánh giá</th>
                  <th>Trạng thái</th>
                  <th style={{ textAlign: 'right' }}>Thao tác</th>
                </tr>
              </thead>
              <tbody>
                {forms.length === 0 && <tr><td colSpan={7} className="muted">Chưa có biểu mẫu phân luồng nào.</td></tr>}
                {forms.map((f) => (
                  <tr key={f.id}>
                    <td>
                      <div className="mono" style={{ fontWeight: 700 }}>{f.code}</div>
                      <div style={{ fontWeight: 600 }}>{f.name}</div>
                      {f.description && <div className="muted" style={{ fontSize: 11.5 }}>{f.description}</div>}
                    </td>
                    <td>
                      <span className="badge info">{f.channelCode}</span>{' '}
                      <span className="badge primary">{f.defaultDealerCode}</span>
                    </td>
                    <td>
                      {(f.questions || []).map((qn) => (
                        <div key={qn.key} style={{ fontSize: 12 }}>
                          • <strong>{qn.label}</strong> <span className="muted mono">({qn.key})</span>
                        </div>
                      ))}
                    </td>
                    <td>
                      <div className="muted" style={{ fontSize: 11.5 }}>Pool mặc định: <strong className="mono">{f.defaultPolicyCode || '—'}</strong></div>
                      {(f.rules || []).map((rl) => (
                        <div key={rl.id} style={{ fontSize: 12, marginTop: 2 }}>
                          <span className="badge secondary">#{rl.priority}</span> {rl.name} → <span className="mono">{rl.targetServiceCode}</span>
                        </div>
                      ))}
                    </td>
                    <td className="tnum"><strong>{f.submissionCount}</strong> lượt</td>
                    <td>
                      <span className={`badge ${f.active ? 'success' : 'secondary'}`}>{f.active ? 'Đang bật' : 'Tạm tắt'}</span>
                    </td>
                    <td style={{ textAlign: 'right', whiteSpace: 'nowrap' }}>
                      <div style={{ display: 'inline-flex', gap: 6, flexWrap: 'wrap' }}>
                        <button type="button" className="btn xs info" onClick={() => openEvaluator(f)}>Kiểm thử (Evaluate)</button>
                        <button type="button" className="btn xs ghost" onClick={() => openEditForm(f)}>Sửa</button>
                        <button type="button" className="btn xs danger" onClick={() => deleteForm(f)}>Xóa</button>
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {tab === 'pools' && (
        <div style={{ display: 'grid', gap: 14 }}>
          <div className="card">
            <div className="card-header">
              <div>
                <h3 className="card-title">Cấu hình Chia tải Weighted Round-Robin (RoundRobinConfig)</h3>
                <div className="muted">Phân bổ luân phiên có trọng số, tự động kiểm tra Buffer Minutes và tải đang xử lý của từng Cố vấn / Khoang / KTV</div>
              </div>
              <button type="button" className="btn sm" onClick={openNewPool}>
                <Icon name="plus" size={14} /> Thêm chính sách Pool
              </button>
            </div>

            <div className="table-wrap" data-no-row-detail="true">
              <table>
                <thead>
                  <tr>
                    <th>Mã Pool &amp; Chiến lược</th>
                    <th>Chi nhánh &amp; Buffer</th>
                    <th>Thành viên &amp; Trọng số (Weight / Tải hôm nay)</th>
                    <th>Con trỏ &amp; Đã gán</th>
                    <th>Thao tác</th>
                  </tr>
                </thead>
                <tbody>
                  {pools.map((p) => (
                    <tr key={p.id}>
                      <td>
                        <div className="mono" style={{ fontWeight: 700 }}>{p.code}</div>
                        <div style={{ fontWeight: 600 }}>{p.name}</div>
                        <span className="badge purple" style={{ marginTop: 4 }}>{STRATEGY_LABEL[p.strategy] || p.strategy}</span>
                      </td>
                      <td>
                        <div><span className="badge primary">{p.dealerCode}</span></div>
                        <div className="muted" style={{ fontSize: 12, marginTop: 4 }}>
                          Buffer: <strong>{p.respectBufferMinutes ? `+${p.defaultBufferMinutes} phút` : 'Tắt'}</strong>
                        </div>
                        <div className="muted" style={{ fontSize: 12 }}>Tải tối đa/slot: <strong>{p.maxConcurrentLoad}</strong></div>
                      </td>
                      <td>
                        <div style={{ display: 'flex', flexDirection: 'column', gap: 4 }}>
                          {(p.weights || []).map((w, idx) => (
                            <div key={`${w.memberCode}-${idx}`} style={{ display: 'flex', gap: 6, alignItems: 'center', flexWrap: 'wrap', fontSize: 12 }}>
                              <span className={`badge ${w.active ? 'success' : 'secondary'}`}>W:{w.weight}</span>
                              <strong>{w.memberName}</strong>
                              <span className="muted mono">({w.bayCode || '—'} · {w.engineerName || '—'})</span>
                              <span className="badge info">Tải: {w.todayLoad ?? 0}/{w.maxLoad}</span>
                            </div>
                          ))}
                        </div>
                      </td>
                      <td className="tnum">
                        <div>Cursor: <strong>#{p.cursorIndex}</strong></div>
                        <div className="muted" style={{ fontSize: 12 }}>Gần nhất: <span className="mono">{p.lastAssignedCode || '—'}</span></div>
                        <div className="muted" style={{ fontSize: 12 }}>Tổng gán: <strong>{p.totalAssignedCount}</strong></div>
                      </td>
                      <td>
                        <div style={{ display: 'flex', gap: 6 }}>
                          <button type="button" className="btn xs ghost" onClick={() => openEditPool(p)}>Cấu hình Weight</button>
                          <button type="button" className="btn xs info" onClick={() => setRrTest((r) => ({ ...r, policyCode: p.code, dealerCode: p.dealerCode }))}>Chọn làm mẫu test</button>
                        </div>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>

          <div className="card">
            <div className="card-header">
              <div>
                <h3 className="card-title">Mô phỏng Chia tải Round-Robin Tiếp theo (Next Assignment Picker)</h3>
                <div className="muted">Kiểm tra thuật toán Weighted Round-Robin tôn trọng Buffer Minutes &amp; không xung đột lịch khoang/KTV</div>
              </div>
            </div>
            <form onSubmit={runRoundRobinNext} className="filter-bar">
              <div className="f-item">
                <label>Chính sách Pool</label>
                <select value={rrTest.policyCode} onChange={(e) => setRrTest((s) => ({ ...s, policyCode: e.target.value }))}>
                  {pools.map((p) => <option key={p.code} value={p.code}>{p.code} — {p.name}</option>)}
                </select>
              </div>
              <div className="f-item">
                <label>Chi nhánh</label>
                <select value={rrTest.dealerCode} onChange={(e) => setRrTest((s) => ({ ...s, dealerCode: e.target.value }))}>
                  <option value="VN001">VN001 - Cầu Giấy</option>
                  <option value="VN002">VN002 - Long Biên</option>
                  <option value="VN003">VN003 - Quận 7</option>
                </select>
              </div>
              <div className="f-item">
                <label>Gói dịch vụ</label>
                <select value={rrTest.serviceCode} onChange={(e) => setRrTest((s) => ({ ...s, serviceCode: e.target.value }))}>
                  <option value="BD-10K">BD-10K (60p + 15p buffer)</option>
                  <option value="BD-40K">BD-40K (120p + 15p buffer)</option>
                  <option value="EV-CHECK">EV-CHECK (60p + 15p buffer)</option>
                  <option value="SC-GAM">SC-GAM (120p + 15p buffer)</option>
                </select>
              </div>
              <div className="f-item">
                <label>Giờ hẹn dự kiến</label>
                <input type="datetime-local" value={rrTest.preferredAt} onChange={(e) => setRrTest((s) => ({ ...s, preferredAt: e.target.value }))} />
              </div>
              <button type="submit" className="btn sm" disabled={rrBusy}>
                {rrBusy ? 'Đang tính tải...' : 'Lấy lượt phân bổ tiếp theo'}
              </button>
            </form>

            {rrResult && (
              <div style={{ display: 'grid', gap: 10 }}>
                <div className="flash ok">
                  <div>
                    <strong>Kết quả đề xuất ({rrResult.strategy}):</strong>{' '}
                    CVDV: <strong>{rrResult.selectedAdvisorName}</strong> · Khoang: <strong className="mono">{rrResult.selectedBayCode || '—'}</strong> ·
                    KTV: <strong>{rrResult.selectedEngineerName || '—'}</strong> · Buffer: <strong>+{rrResult.bufferMinutes}p</strong>
                    <div style={{ fontSize: 12, marginTop: 2 }}>{rrResult.selectionReason}</div>
                  </div>
                </div>
                <div className="table-wrap">
                  <table data-no-row-detail="true">
                    <thead>
                      <tr>
                        <th>Thành viên</th>
                        <th>Khoang / KTV</th>
                        <th>Trọng số</th>
                        <th>Tải khung giờ</th>
                        <th>Tải trong ngày</th>
                        <th>Điểm hiệu dụng</th>
                        <th>Trạng thái ứng viên</th>
                      </tr>
                    </thead>
                    <tbody>
                      {(rrResult.candidatesEvaluated || []).map((c) => (
                        <tr key={c.memberCode}>
                          <td><strong>{c.memberName}</strong> <span className="muted mono">({c.memberCode})</span></td>
                          <td className="mono">{c.bayCode || '—'} · {c.engineerName || '—'}</td>
                          <td className="tnum"><strong>{c.weight}</strong></td>
                          <td className="tnum">{c.activeWindowLoad}</td>
                          <td className="tnum">{c.activeDayLoad}</td>
                          <td className="tnum"><strong>{c.effectiveScore}</strong></td>
                          <td>
                            {c.eligible
                              ? <span className="badge success">Đủ điều kiện</span>
                              : <span className="badge danger">{c.exclusionReason}</span>}
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              </div>
            )}
          </div>
        </div>
      )}

      {/* Modal: Routing Form Builder */}
      {formModal !== null && (
        <Modal
          title={formModal === 'new' ? 'Tạo Biểu mẫu Phân luồng Mới' : `Chỉnh sửa Biểu mẫu ${formDraft.code}`}
          wide
          onClose={() => setFormModal(null)}
          footer={
            <>
              <button type="button" className="btn ghost" onClick={() => setFormModal(null)}>Hủy</button>
              <button type="submit" form="routingFormBuilder" className="btn">Lưu biểu mẫu &amp; Luật</button>
            </>
          }
        >
          <form id="routingFormBuilder" onSubmit={saveForm} style={{ display: 'grid', gap: 14 }}>
            <div className="form-grid">
              <div>
                <label>Mã biểu mẫu *</label>
                <input required value={formDraft.code} onChange={(e) => setFormDraft((d) => ({ ...d, code: e.target.value }))} disabled={formModal !== 'new'} />
              </div>
              <div>
                <label>Tên biểu mẫu *</label>
                <input required value={formDraft.name} onChange={(e) => setFormDraft((d) => ({ ...d, name: e.target.value }))} />
              </div>
              <div>
                <label>Kênh áp dụng</label>
                <select value={formDraft.channelCode} onChange={(e) => setFormDraft((d) => ({ ...d, channelCode: e.target.value }))}>
                  <option value="Portal">Portal Web Khách hàng</option>
                  <option value="ZaloMiniApp">Zalo Mini App</option>
                  <option value="Hotline">Tổng đài CSKH</option>
                </select>
              </div>
              <div>
                <label>Chi nhánh mặc định</label>
                <select value={formDraft.defaultDealerCode} onChange={(e) => setFormDraft((d) => ({ ...d, defaultDealerCode: e.target.value }))}>
                  <option value="VN001">VN001 - Cầu Giấy</option>
                  <option value="VN002">VN002 - Long Biên</option>
                  <option value="VN003">VN003 - Quận 7</option>
                </select>
              </div>
              <div>
                <label>Pool Round-Robin mặc định</label>
                <select value={formDraft.defaultPolicyCode} onChange={(e) => setFormDraft((d) => ({ ...d, defaultPolicyCode: e.target.value }))}>
                  <option value="">-- Tự động theo chi nhánh --</option>
                  {pools.map((p) => <option key={p.code} value={p.code}>{p.code} — {p.name}</option>)}
                </select>
              </div>
              <div>
                <label>Mô tả</label>
                <input value={formDraft.description} onChange={(e) => setFormDraft((d) => ({ ...d, description: e.target.value }))} />
              </div>
            </div>

            <div className="card" style={{ marginBottom: 0, background: '#f8fafc' }}>
              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 8 }}>
                <strong>1. Câu hỏi Sàng lọc Đầu vào ({formDraft.questions.length})</strong>
                <button
                  type="button"
                  className="btn xs ghost"
                  onClick={() => setFormDraft((d) => ({
                    ...d,
                    questions: [...d.questions, { key: `q_${d.questions.length + 1}`, label: 'Câu hỏi mới', type: 'select', options: ['Lựa chọn A', 'Lựa chọn B'], required: false }]
                  }))}
                >
                  + Thêm câu hỏi
                </button>
              </div>
              <div style={{ display: 'grid', gap: 8 }}>
                {formDraft.questions.map((qn, idx) => (
                  <div key={idx} className="form-grid-3" style={{ alignItems: 'end', padding: 8, background: '#fff', borderRadius: 8, border: '1px solid var(--border)' }}>
                    <div>
                      <label>Mã biến (Key)</label>
                      <input value={qn.key} onChange={(e) => {
                        const next = [...formDraft.questions];
                        next[idx] = { ...next[idx], key: e.target.value };
                        setFormDraft((d) => ({ ...d, questions: next }));
                      }} />
                    </div>
                    <div>
                      <label>Nhãn câu hỏi</label>
                      <input value={qn.label} onChange={(e) => {
                        const next = [...formDraft.questions];
                        next[idx] = { ...next[idx], label: e.target.value };
                        setFormDraft((d) => ({ ...d, questions: next }));
                      }} />
                    </div>
                    <div style={{ display: 'flex', gap: 6, alignItems: 'flex-end' }}>
                      <div style={{ flex: 1 }}>
                        <label>Tùy chọn (phẩy)</label>
                        <input
                          value={Array.isArray(qn.options) ? qn.options.join(', ') : (qn.options || '')}
                          onChange={(e) => {
                            const next = [...formDraft.questions];
                            next[idx] = { ...next[idx], options: e.target.value.split(',').map((s) => s.trim()) };
                            setFormDraft((d) => ({ ...d, questions: next }));
                          }}
                        />
                      </div>
                      <button
                        type="button"
                        className="btn xs danger"
                        onClick={() => setFormDraft((d) => ({ ...d, questions: d.questions.filter((_, i) => i !== idx) }))}
                      >
                        Xóa
                      </button>
                    </div>
                  </div>
                ))}
              </div>
            </div>

            <div className="card" style={{ marginBottom: 0, background: '#f8fafc' }}>
              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 8 }}>
                <strong>2. Luật Định tuyến &amp; Gán Pool ({formDraft.rules.length})</strong>
                <button
                  type="button"
                  className="btn xs ghost"
                  onClick={() => setFormDraft((d) => ({
                    ...d,
                    rules: [...d.rules, {
                      id: `r-${Date.now()}`,
                      name: 'Luật phân luồng mới',
                      priority: d.rules.length + 1,
                      conditions: [{ field: d.questions[0]?.key || 'fuelType', op: 'eq', value: 'EV' }],
                      targetDealerCode: d.defaultDealerCode || 'VN001',
                      targetBayGroup: 'EM',
                      targetBayType: 'Bảo dưỡng nhanh',
                      targetServiceCode: 'BD-10K',
                      assignmentPolicyCode: d.defaultPolicyCode || 'POOL-VN001-ALL',
                      estimatedMinutes: 60,
                      autoConfirm: false
                    }]
                  }))}
                >
                  + Thêm luật định tuyến
                </button>
              </div>
              <div style={{ display: 'grid', gap: 8 }}>
                {formDraft.rules.map((rl, idx) => {
                  const cond = rl.conditions?.[0] || { field: 'fuelType', op: 'eq', value: '' };
                  return (
                    <div key={rl.id || idx} style={{ padding: 10, background: '#fff', borderRadius: 8, border: '1px solid var(--border)', display: 'grid', gap: 8 }}>
                      <div className="form-grid-3">
                        <div>
                          <label>Tên luật</label>
                          <input value={rl.name} onChange={(e) => {
                            const next = [...formDraft.rules];
                            next[idx] = { ...next[idx], name: e.target.value };
                            setFormDraft((d) => ({ ...d, rules: next }));
                          }} />
                        </div>
                        <div>
                          <label>Điều kiện: Trường / Toán tử / Giá trị</label>
                          <div style={{ display: 'grid', gridTemplateColumns: '1fr 78px 1fr', gap: 4 }}>
                            <input value={cond.field} onChange={(e) => {
                              const next = [...formDraft.rules];
                              next[idx] = { ...next[idx], conditions: [{ ...cond, field: e.target.value }] };
                              setFormDraft((d) => ({ ...d, rules: next }));
                            }} />
                            <select value={cond.op} onChange={(e) => {
                              const next = [...formDraft.rules];
                              next[idx] = { ...next[idx], conditions: [{ ...cond, op: e.target.value }] };
                              setFormDraft((d) => ({ ...d, rules: next }));
                            }}>
                              <option value="eq">=</option>
                              <option value="contains">chứa</option>
                              <option value="gte">&gt;=</option>
                              <option value="lte">&lt;=</option>
                            </select>
                            <input value={cond.value} onChange={(e) => {
                              const next = [...formDraft.rules];
                              next[idx] = { ...next[idx], conditions: [{ ...cond, value: e.target.value }] };
                              setFormDraft((d) => ({ ...d, rules: next }));
                            }} />
                          </div>
                        </div>
                        <div>
                          <label>Gói DV đích / Pool Round-Robin</label>
                          <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr auto', gap: 4 }}>
                            <input value={rl.targetServiceCode || ''} onChange={(e) => {
                              const next = [...formDraft.rules];
                              next[idx] = { ...next[idx], targetServiceCode: e.target.value };
                              setFormDraft((d) => ({ ...d, rules: next }));
                            }} placeholder="BD-10K" />
                            <input value={rl.assignmentPolicyCode || ''} onChange={(e) => {
                              const next = [...formDraft.rules];
                              next[idx] = { ...next[idx], assignmentPolicyCode: e.target.value };
                              setFormDraft((d) => ({ ...d, rules: next }));
                            }} placeholder="POOL-VN001-ALL" />
                            <button type="button" className="btn xs danger" onClick={() => setFormDraft((d) => ({ ...d, rules: d.rules.filter((_, i) => i !== idx) }))}>Xóa</button>
                          </div>
                        </div>
                      </div>
                    </div>
                  );
                })}
              </div>
            </div>
          </form>
        </Modal>
      )}

      {/* Modal: Evaluate Pre-Qualification Form */}
      {evalTarget && (
        <Modal
          title={`Kiểm thử Biểu mẫu Phân luồng · ${evalTarget.code}`}
          wide
          onClose={() => setEvalTarget(null)}
          footer={
            <>
              <button type="button" className="btn ghost" onClick={() => setEvalTarget(null)}>Đóng</button>
              <button type="submit" form="evalForm" className="btn" disabled={evalBusy}>
                {evalBusy ? 'Đang định tuyến...' : 'Chạy Đánh giá & Phân bổ Round-Robin'}
              </button>
            </>
          }
        >
          <form id="evalForm" onSubmit={runEvaluate} style={{ display: 'grid', gap: 12 }}>
            <div className="form-grid">
              {(evalTarget.questions || []).map((qn) => (
                <div key={qn.key}>
                  <label>{qn.label}</label>
                  {qn.options && qn.options.length > 0 ? (
                    <select
                      value={evalAnswers[qn.key] ?? ''}
                      onChange={(e) => setEvalAnswers((a) => ({ ...a, [qn.key]: e.target.value }))}
                    >
                      {qn.options.map((opt) => <option key={opt} value={opt}>{opt}</option>)}
                    </select>
                  ) : (
                    <input
                      type={qn.type === 'number' ? 'number' : 'text'}
                      value={evalAnswers[qn.key] ?? ''}
                      onChange={(e) => setEvalAnswers((a) => ({ ...a, [qn.key]: e.target.value }))}
                    />
                  )}
                </div>
              ))}
              <div>
                <label>Giờ hẹn mong muốn</label>
                <input type="datetime-local" value={evalPreferredAt} onChange={(e) => setEvalPreferredAt(e.target.value)} />
              </div>
              <div style={{ display: 'flex', alignItems: 'center', paddingTop: 18 }}>
                <label style={{ display: 'inline-flex', alignItems: 'center', gap: 6, margin: 0 }}>
                  <input type="checkbox" checked={evalCommit} onChange={(e) => setEvalCommit(e.target.checked)} />
                  Tăng con trỏ Round-Robin khi thử
                </label>
              </div>
            </div>

            {evalResult && (
              <div className="card" style={{ marginBottom: 0, background: 'var(--brand-soft)', borderColor: 'var(--brand-border)' }}>
                <div style={{ fontWeight: 700, marginBottom: 6 }}>
                  {evalResult.matched
                    ? `Khớp luật #${evalResult.matchedRule?.priority}: ${evalResult.matchedRule?.name}`
                    : 'Không khớp luật riêng — Áp dụng cấu hình mặc định'}
                </div>
                <div className="form-grid" style={{ fontSize: 13 }}>
                  <div>Chi nhánh: <strong>{evalResult.recommendation?.dealerCode}</strong></div>
                  <div>Gói dịch vụ đề xuất: <strong className="mono">{evalResult.recommendation?.serviceCode}</strong> ({evalResult.recommendation?.serviceName})</div>
                  <div>Loại khoang: <strong>{evalResult.recommendation?.bayType}</strong> ({evalResult.recommendation?.estimatedMinutes}p + {evalResult.recommendation?.bufferMinutes}p)</div>
                  <div>Auto-Confirm: <strong>{evalResult.recommendation?.autoConfirm ? 'Có' : 'Cần xác nhận'}</strong></div>
                </div>
                {evalResult.assignment && (
                  <div style={{ marginTop: 10, paddingTop: 10, borderTop: '1px solid var(--brand-border)', fontSize: 13 }}>
                    <strong>Round-Robin Đề xuất ({evalResult.assignment.policyCode}):</strong>{' '}
                    CVDV <strong>{evalResult.assignment.selectedAdvisorName}</strong> ·
                    Khoang <strong className="mono">{evalResult.assignment.selectedBayCode || '—'}</strong> ·
                    KTV <strong>{evalResult.assignment.selectedEngineerName || '—'}</strong>
                    <div className="muted" style={{ fontSize: 12, marginTop: 2 }}>{evalResult.assignment.selectionReason}</div>
                  </div>
                )}
              </div>
            )}
          </form>
        </Modal>
      )}

      {/* Modal: Round-Robin Policy Editor */}
      {poolModal !== null && (
        <Modal
          title={poolModal === 'new' ? 'Tạo Chính sách Weighted Round-Robin' : `Cấu hình Pool ${poolDraft.code}`}
          wide
          onClose={() => setPoolModal(null)}
          footer={
            <>
              <button type="button" className="btn ghost" onClick={() => setPoolModal(null)}>Hủy</button>
              <button type="submit" form="poolForm" className="btn">Lưu chính sách Pool</button>
            </>
          }
        >
          <form id="poolForm" onSubmit={savePool} style={{ display: 'grid', gap: 12 }}>
            <div className="form-grid">
              <div>
                <label>Mã Pool *</label>
                <input required value={poolDraft.code} onChange={(e) => setPoolDraft((p) => ({ ...p, code: e.target.value }))} disabled={poolModal !== 'new'} />
              </div>
              <div>
                <label>Tên chính sách *</label>
                <input required value={poolDraft.name} onChange={(e) => setPoolDraft((p) => ({ ...p, name: e.target.value }))} />
              </div>
              <div>
                <label>Chi nhánh</label>
                <select value={poolDraft.dealerCode} onChange={(e) => setPoolDraft((p) => ({ ...p, dealerCode: e.target.value }))}>
                  <option value="VN001">VN001 - Cầu Giấy</option>
                  <option value="VN002">VN002 - Long Biên</option>
                  <option value="VN003">VN003 - Quận 7</option>
                </select>
              </div>
              <div>
                <label>Chiến lược chia tải</label>
                <select value={poolDraft.strategy} onChange={(e) => setPoolDraft((p) => ({ ...p, strategy: e.target.value }))}>
                  <option value="WeightedRoundRobin">Weighted Round-Robin (Theo trọng số)</option>
                  <option value="LeastLoad">Ít việc nhất (Least Load)</option>
                  <option value="SkillMatch">Khớp kỹ năng &amp; Nhóm khoang</option>
                </select>
              </div>
              <div>
                <label>Buffer mặc định giữa các ca (phút)</label>
                <input type="number" min="0" max="120" value={poolDraft.defaultBufferMinutes} onChange={(e) => setPoolDraft((p) => ({ ...p, defaultBufferMinutes: e.target.value }))} />
              </div>
              <div>
                <label>Tải đồng thời tối đa / thành viên</label>
                <input type="number" min="1" max="20" value={poolDraft.maxConcurrentLoad} onChange={(e) => setPoolDraft((p) => ({ ...p, maxConcurrentLoad: e.target.value }))} />
              </div>
            </div>

            <label style={{ display: 'inline-flex', alignItems: 'center', gap: 6, margin: 0 }}>
              <input type="checkbox" checked={poolDraft.respectBufferMinutes} onChange={(e) => setPoolDraft((p) => ({ ...p, respectBufferMinutes: e.target.checked }))} />
              Tôn trọng Buffer Minutes khi kiểm tra trùng khoang &amp; KTV
            </label>

            <div className="card" style={{ marginBottom: 0, background: '#f8fafc' }}>
              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 8 }}>
                <strong>Danh sách Thành viên &amp; Trọng số ({poolDraft.weights.length})</strong>
                <button
                  type="button"
                  className="btn xs ghost"
                  onClick={() => setPoolDraft((p) => ({
                    ...p,
                    weights: [...p.weights, { memberCode: `CVDV-0${p.weights.length + 1}`, memberName: 'Cố vấn mới', memberType: 'Advisor', weight: 1, bayCode: 'KHOANG-01', engineerCode: 'KTV-01', engineerName: 'Nguyễn Văn Hùng', maxLoad: 4, active: true }]
                  }))}
                >
                  + Thêm thành viên
                </button>
              </div>
              <div style={{ display: 'grid', gap: 8 }}>
                {poolDraft.weights.map((w, idx) => (
                  <div key={idx} className="form-grid-3" style={{ padding: 8, background: '#fff', borderRadius: 8, border: '1px solid var(--border)' }}>
                    <div>
                      <label>Mã &amp; Tên CVDV</label>
                      <input value={w.memberName} onChange={(e) => {
                        const next = [...poolDraft.weights];
                        next[idx] = { ...next[idx], memberName: e.target.value };
                        setPoolDraft((p) => ({ ...p, weights: next }));
                      }} />
                    </div>
                    <div>
                      <label>Khoang / KTV gắn kèm</label>
                      <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 4 }}>
                        <input value={w.bayCode || ''} onChange={(e) => {
                          const next = [...poolDraft.weights];
                          next[idx] = { ...next[idx], bayCode: e.target.value };
                          setPoolDraft((p) => ({ ...p, weights: next }));
                        }} placeholder="KHOANG-01" />
                        <input value={w.engineerName || ''} onChange={(e) => {
                          const next = [...poolDraft.weights];
                          next[idx] = { ...next[idx], engineerName: e.target.value };
                          setPoolDraft((p) => ({ ...p, weights: next }));
                        }} placeholder="Tên KTV" />
                      </div>
                    </div>
                    <div style={{ display: 'flex', gap: 6, alignItems: 'flex-end' }}>
                      <div style={{ flex: 1 }}>
                        <label>Trọng số (Weight)</label>
                        <input type="number" min="1" max="10" value={w.weight} onChange={(e) => {
                          const next = [...poolDraft.weights];
                          next[idx] = { ...next[idx], weight: e.target.value };
                          setPoolDraft((p) => ({ ...p, weights: next }));
                        }} />
                      </div>
                      <button type="button" className="btn xs danger" onClick={() => setPoolDraft((p) => ({ ...p, weights: p.weights.filter((_, i) => i !== idx) }))}>
                        Xóa
                      </button>
                    </div>
                  </div>
                ))}
              </div>
            </div>
          </form>
        </Modal>
      )}
    </div>
  );
}
