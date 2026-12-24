using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MiniBooking.Data;
using MiniBooking.Endpoints;
using MiniBooking.Models;

namespace MiniBooking.Services;

public sealed record RoutingQuestionDto(
    string Key,
    string Label,
    string Type = "select",
    List<string>? Options = null,
    bool Required = false);

public sealed record RoutingConditionDto(
    string Field,
    string Op,
    string Value);

public sealed record RoutingRuleDto(
    string Id,
    string Name,
    int Priority = 1,
    List<RoutingConditionDto>? Conditions = null,
    string TargetDealerCode = "VN001",
    string? TargetBayGroup = null,
    string? TargetBayType = null,
    string? TargetServiceCode = null,
    string? AssignmentPolicyCode = null,
    int EstimatedMinutes = 60,
    bool AutoConfirm = false);

public sealed record UpsertRoutingFormDto(
    string Code,
    string Name,
    string? Description = null,
    string ChannelCode = "Portal",
    List<RoutingQuestionDto>? Questions = null,
    List<RoutingRuleDto>? Rules = null,
    string DefaultDealerCode = "VN001",
    string? DefaultPolicyCode = null,
    bool Active = true);

public sealed record EvaluateRoutingFormDto(
    Dictionary<string, JsonElement>? Answers = null,
    DateTime? PreferredAt = null,
    string? DealerCode = null,
    bool CommitAssignment = false);

public sealed record PoolMemberWeightDto(
    string MemberCode,
    string MemberName,
    string MemberType = "Advisor",
    int Weight = 1,
    string? BayCode = null,
    string? EngineerCode = null,
    string? EngineerName = null,
    string? BayGroup = null,
    string? SkillTag = null,
    int MaxLoad = 4,
    bool Active = true);

public sealed record UpsertAssignmentPoolDto(
    string Code,
    string Name,
    string DealerCode = "VN001",
    string TargetType = "AdvisorAndBay",
    string Strategy = "WeightedRoundRobin",
    bool RespectBufferMinutes = true,
    int DefaultBufferMinutes = 15,
    int MaxConcurrentLoad = 4,
    List<PoolMemberWeightDto>? Weights = null,
    bool Active = true);

public sealed record RoundRobinNextDto(
    long? PolicyId = null,
    string? PolicyCode = null,
    string? DealerCode = null,
    string? ServiceCode = null,
    string? BayGroup = null,
    string? BayType = null,
    DateTime? PreferredAt = null,
    int? EstimatedMinutes = null,
    int? BufferMinutes = null,
    bool CommitCursor = true);

public sealed record RoundRobinCandidateReport(
    string MemberCode,
    string MemberName,
    string? BayCode,
    string? EngineerCode,
    string? EngineerName,
    int Weight,
    int ActiveWindowLoad,
    int ActiveDayLoad,
    bool Eligible,
    string? ExclusionReason,
    double EffectiveScore);

public sealed record RoundRobinPickResult(
    long PolicyId,
    string PolicyCode,
    string Strategy,
    string DealerCode,
    DateTime WindowStart,
    DateTime WindowEnd,
    int EstimatedMinutes,
    int BufferMinutes,
    string? SelectedAdvisorCode,
    string? SelectedAdvisorName,
    string? SelectedBayCode,
    string? SelectedEngineerCode,
    string? SelectedEngineerName,
    int NextCursorIndex,
    string SelectionReason,
    List<RoundRobinCandidateReport> CandidatesEvaluated);

public sealed record MarkNoShowDto(
    string? Reason = null,
    string? ReasonCode = null,
    string? Channel = null,
    string? OfferNote = null,
    int? ValidityHours = null,
    string? Actor = null);

public sealed record TokenRescheduleDto(
    DateTime NewPreferredAt,
    string? BayCode = null,
    string? Engineer = null,
    string? AdvisorName = null,
    string? Note = null);

public sealed record UpsertAutomationRuleDto(
    string Code,
    string Name,
    string? Description = null,
    string RuleType = "SlaEscalation",
    string TriggerEvent = "SlaBreach",
    string TargetStatus = "Requested",
    int SlaThresholdMinutes = 30,
    string? ConditionJson = null,
    string ActionType = "EscalateAndNotify",
    string EscalateToRole = "Quản đốc Xưởng",
    string NotifyChannel = "ZNS+SMS",
    string? ActionConfigJson = null,
    int Priority = 1,
    bool Active = true);

public sealed record EscalationStepDto(
    int Level,
    int AfterMinutes,
    string EscalateToRole,
    string NotifyChannel = "ZNS+SMS",
    string ActionType = "EscalateAndNotify",
    string? Note = null);

public sealed record CreateSlaPolicyEscalationDto(
    int? Level = null,
    int? AfterMinutes = null,
    string? EscalateToRole = null,
    string? NotifyChannel = null,
    string? ActionType = null,
    string? EntityCode = null,
    string? CustomerName = null,
    string? Phone = null,
    string? DealerCode = null,
    int? OverdueMinutes = null,
    string? Note = null,
    bool TriggerScan = false,
    List<EscalationStepDto>? EscalationLevels = null);

public interface IRoundRobinAndRoutingService
{
    Task<object> ListRoutingFormsAsync(string? q, bool? activeOnly);
    Task<RoutingForm> UpsertRoutingFormAsync(UpsertRoutingFormDto dto, long? id = null);
    Task<bool> DeleteRoutingFormAsync(long id);
    Task<object?> EvaluateRoutingFormAsync(long id, EvaluateRoutingFormDto dto);

    Task<object> ListAssignmentPoliciesAsync(string? dealerCode);
    Task<AgentAssignmentPool> UpsertAssignmentPolicyAsync(UpsertAssignmentPoolDto dto, long? id = null);
    Task<bool> DeleteAssignmentPolicyAsync(long id);
    Task<RoundRobinPickResult> PickNextAsync(RoundRobinNextDto dto);

    Task<object?> MarkNoShowAsync(string idOrCode, MarkNoShowDto? dto, string actor);
    Task<object> ListNoShowRecoveriesAsync(string? status, int page = 1, int pageSize = 25);
    Task<object?> RescheduleByTokenAsync(string token, TokenRescheduleDto dto, string actor);

    Task<object> ListAutomationRulesAsync(string? ruleType);
    Task<AutomationRule> UpsertAutomationRuleAsync(UpsertAutomationRuleDto dto, long? id = null);
    Task<bool> DeleteAutomationRuleAsync(long id);
    Task<object?> DryRunAutomationRuleAsync(long id);

    Task<object> ListSlaEscalationsAsync(string? status, int page = 1, int pageSize = 25);
    Task<object?> AcknowledgeSlaEscalationAsync(long id, string actor);
    Task<object> ScanAndEscalateSlaBreachesAsync(CancellationToken ct = default);
    Task<object?> GetSlaPolicyEscalationsAsync(long policyId, CancellationToken ct = default);
    Task<object?> CreateOrTriggerSlaPolicyEscalationAsync(long policyId, CreateSlaPolicyEscalationDto? dto, string actor, CancellationToken ct = default);
}

public sealed class RoundRobinAndRoutingService(
    AppDbContext db,
    ITenantContext tenant,
    NoShowWaitlistStore? noShowStore = null) : IRoundRobinAndRoutingService
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);
    private Guid Org => tenant.OrgId;

    private static DateTime PlannedEnd(Appointment a) =>
        a.PlannedEndAt ?? a.PreferredAt.AddMinutes(Math.Max(15, a.EstimatedMinutes) + Math.Max(0, a.BufferMinutes));

    private static bool IntervalsOverlap(DateTime aStart, DateTime aEnd, DateTime bStart, DateTime bEnd) =>
        aStart < bEnd && bStart < aEnd;

    // ===== 1. PRE-QUALIFICATION ROUTING FORMS =====

    public async Task<object> ListRoutingFormsAsync(string? q, bool? activeOnly)
    {
        var query = db.RoutingForms.AsNoTracking().Where(f => f.OrgId == Org);
        if (activeOnly == true) query = query.Where(f => f.Active);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim().ToLowerInvariant();
            query = query.Where(f => f.Code.ToLower().Contains(term) || f.Name.ToLower().Contains(term));
        }

        var rows = await query.OrderByDescending(f => f.Active).ThenBy(f => f.Code).ToListAsync();
        var items = rows.Select(f => new
        {
            f.Id,
            f.Code,
            f.Name,
            f.Description,
            f.ChannelCode,
            f.DefaultDealerCode,
            f.DefaultPolicyCode,
            f.SubmissionCount,
            f.Active,
            f.CreatedAt,
            f.UpdatedAt,
            questions = DeserializeList<RoutingQuestionDto>(f.QuestionsJson),
            rules = DeserializeList<RoutingRuleDto>(f.RulesJson)
        }).ToList();

        return new { items, total = items.Count };
    }

    public async Task<RoutingForm> UpsertRoutingFormAsync(UpsertRoutingFormDto dto, long? id = null)
    {
        var code = dto.Code.Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(dto.Name))
            throw new InvalidOperationException("Cần nhập mã biểu mẫu (Code) và tên biểu mẫu (Name).");

        RoutingForm? entity = id.HasValue
            ? await db.RoutingForms.FirstOrDefaultAsync(f => f.OrgId == Org && f.Id == id.Value)
            : await db.RoutingForms.FirstOrDefaultAsync(f => f.OrgId == Org && f.Code == code);

        if (entity is null)
        {
            entity = new RoutingForm { OrgId = Org, Code = code, CreatedAt = DateTime.Now };
            db.RoutingForms.Add(entity);
        }

        entity.Code = code;
        entity.Name = dto.Name.Trim();
        entity.Description = dto.Description?.Trim();
        entity.ChannelCode = string.IsNullOrWhiteSpace(dto.ChannelCode) ? "Portal" : dto.ChannelCode.Trim();
        entity.DefaultDealerCode = string.IsNullOrWhiteSpace(dto.DefaultDealerCode) ? "VN001" : dto.DefaultDealerCode.Trim().ToUpperInvariant();
        entity.DefaultPolicyCode = string.IsNullOrWhiteSpace(dto.DefaultPolicyCode) ? null : dto.DefaultPolicyCode.Trim().ToUpperInvariant();
        entity.QuestionsJson = JsonSerializer.Serialize(dto.Questions ?? [], JsonOpts);
        entity.RulesJson = JsonSerializer.Serialize(dto.Rules ?? [], JsonOpts);
        entity.Active = dto.Active;
        entity.UpdatedAt = DateTime.Now;

        await db.SaveChangesAsync();
        return entity;
    }

    public async Task<bool> DeleteRoutingFormAsync(long id)
    {
        var entity = await db.RoutingForms.FirstOrDefaultAsync(f => f.OrgId == Org && f.Id == id);
        if (entity is null) return false;
        db.RoutingForms.Remove(entity);
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<object?> EvaluateRoutingFormAsync(long id, EvaluateRoutingFormDto dto)
    {
        var form = await db.RoutingForms.FirstOrDefaultAsync(f => f.OrgId == Org && f.Id == id);
        if (form is null) return null;

        var rules = DeserializeList<RoutingRuleDto>(form.RulesJson)
            .OrderBy(r => r.Priority)
            .ToList();
        var answers = dto.Answers ?? new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);

        RoutingRuleDto? matchedRule = null;
        foreach (var rule in rules)
        {
            var conds = rule.Conditions ?? [];
            if (conds.Count == 0 || conds.All(c => EvaluateCondition(answers, c)))
            {
                matchedRule = rule;
                break;
            }
        }

        var dealerCode = !string.IsNullOrWhiteSpace(dto.DealerCode)
            ? dto.DealerCode.Trim().ToUpperInvariant()
            : matchedRule?.TargetDealerCode ?? form.DefaultDealerCode;
        var serviceCode = matchedRule?.TargetServiceCode ?? "BD-10K";
        var catalog = await db.ServiceCatalogs.AsNoTracking()
            .FirstOrDefaultAsync(s => s.OrgId == Org && s.ServiceCode == serviceCode);

        var estMin = matchedRule?.EstimatedMinutes > 0
            ? matchedRule.EstimatedMinutes
            : catalog?.StdDurationMinutes ?? 60;
        var policyCode = matchedRule?.AssignmentPolicyCode ?? form.DefaultPolicyCode;

        RoundRobinPickResult? assignment = null;
        try
        {
            assignment = await PickNextAsync(new RoundRobinNextDto(
                PolicyCode: policyCode,
                DealerCode: dealerCode,
                ServiceCode: serviceCode,
                BayGroup: matchedRule?.TargetBayGroup,
                BayType: matchedRule?.TargetBayType ?? catalog?.RequiredBayType,
                PreferredAt: dto.PreferredAt ?? DateTime.Today.AddDays(1).AddHours(9),
                EstimatedMinutes: estMin,
                BufferMinutes: catalog?.BufferMinutes,
                CommitCursor: dto.CommitAssignment));
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.TraceWarning("RoutingForm PickNext fallback: {0}", ex.Message);
        }

        form.SubmissionCount += 1;
        form.UpdatedAt = DateTime.Now;
        await db.SaveChangesAsync();

        return new
        {
            formId = form.Id,
            formCode = form.Code,
            formName = form.Name,
            matched = matchedRule is not null,
            matchedRule,
            recommendation = new
            {
                dealerCode,
                serviceCode,
                serviceName = catalog?.Name ?? serviceCode,
                bayGroup = matchedRule?.TargetBayGroup,
                bayType = matchedRule?.TargetBayType ?? catalog?.RequiredBayType ?? "Bảo dưỡng nhanh",
                estimatedMinutes = estMin,
                bufferMinutes = catalog?.BufferMinutes ?? 15,
                assignmentPolicyCode = assignment?.PolicyCode ?? policyCode,
                autoConfirm = matchedRule?.AutoConfirm ?? false
            },
            assignment
        };
    }

    private static bool EvaluateCondition(Dictionary<string, JsonElement> answers, RoutingConditionDto cond)
    {
        var key = answers.Keys.FirstOrDefault(k => string.Equals(k, cond.Field, StringComparison.OrdinalIgnoreCase));
        if (key is null) return false;
        var raw = ExtractString(answers[key]);
        var target = cond.Value ?? string.Empty;
        var op = (cond.Op ?? "eq").Trim().ToLowerInvariant();

        return op switch
        {
            "eq" or "equals" => string.Equals(raw, target, StringComparison.OrdinalIgnoreCase),
            "neq" => !string.Equals(raw, target, StringComparison.OrdinalIgnoreCase),
            "contains" => raw.Contains(target, StringComparison.OrdinalIgnoreCase),
            "in" => target.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Any(t => string.Equals(t, raw, StringComparison.OrdinalIgnoreCase)),
            "gte" => TryNum(raw, out var a1) && TryNum(target, out var b1) && a1 >= b1,
            "lte" => TryNum(raw, out var a2) && TryNum(target, out var b2) && a2 <= b2,
            "gt" => TryNum(raw, out var a3) && TryNum(target, out var b3) && a3 > b3,
            "lt" => TryNum(raw, out var a4) && TryNum(target, out var b4) && a4 < b4,
            _ => false
        };
    }

    private static string ExtractString(JsonElement el) => el.ValueKind switch
    {
        JsonValueKind.String => el.GetString() ?? string.Empty,
        JsonValueKind.Number => el.GetRawText(),
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        _ => el.GetRawText()
    };

    private static bool TryNum(string s, out decimal val) =>
        decimal.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out val);

    // ===== 2. WEIGHTED ROUND-ROBIN ASSIGNMENT POLICIES =====

    public async Task<object> ListAssignmentPoliciesAsync(string? dealerCode)
    {
        var query = db.AgentAssignmentPools.AsNoTracking().Where(p => p.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(dealerCode))
        {
            var dc = dealerCode.Trim().ToUpperInvariant();
            query = query.Where(p => p.DealerCode == dc);
        }

        var pools = await query.OrderBy(p => p.DealerCode).ThenBy(p => p.Code).ToListAsync();
        var today = DateTime.Today;
        var tomorrow = today.AddDays(1);
        var activeStatuses = new[]
        {
            ApptStatus.Requested, ApptStatus.Confirmed, ApptStatus.CheckedIn,
            ApptStatus.AssignedBayAndTech, ApptStatus.InService, ApptStatus.QualityCheck, ApptStatus.ReadyForPickup
        };
        var todayAppts = await db.Appointments.AsNoTracking()
            .Where(a => a.OrgId == Org && a.PreferredAt >= today && a.PreferredAt < tomorrow && activeStatuses.Contains(a.Status))
            .ToListAsync();

        var items = pools.Select(p =>
        {
            var members = DeserializeList<PoolMemberWeightDto>(p.WeightsJson);
            var enrichedMembers = members.Select(m =>
            {
                var load = todayAppts.Count(a =>
                    string.Equals(a.AdvisorName, m.MemberName, StringComparison.OrdinalIgnoreCase)
                    || (!string.IsNullOrWhiteSpace(m.BayCode) && string.Equals(a.BayCode, m.BayCode, StringComparison.OrdinalIgnoreCase))
                    || (!string.IsNullOrWhiteSpace(m.EngineerName) && string.Equals(a.Engineer, m.EngineerName, StringComparison.OrdinalIgnoreCase)));
                return new
                {
                    m.MemberCode,
                    m.MemberName,
                    m.MemberType,
                    m.Weight,
                    m.BayCode,
                    m.EngineerCode,
                    m.EngineerName,
                    m.BayGroup,
                    m.SkillTag,
                    m.MaxLoad,
                    m.Active,
                    todayLoad = load
                };
            }).ToList();

            return new
            {
                p.Id,
                p.Code,
                p.Name,
                p.DealerCode,
                p.TargetType,
                p.Strategy,
                p.RespectBufferMinutes,
                p.DefaultBufferMinutes,
                p.MaxConcurrentLoad,
                p.CursorIndex,
                p.LastAssignedCode,
                p.TotalAssignedCount,
                p.Active,
                p.CreatedAt,
                p.UpdatedAt,
                weights = enrichedMembers
            };
        }).ToList();

        return new { items, total = items.Count };
    }

    public async Task<AgentAssignmentPool> UpsertAssignmentPolicyAsync(UpsertAssignmentPoolDto dto, long? id = null)
    {
        var code = dto.Code.Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(dto.Name))
            throw new InvalidOperationException("Cần nhập mã chính sách (Code) và tên chính sách (Name).");

        AgentAssignmentPool? pool = id.HasValue
            ? await db.AgentAssignmentPools.FirstOrDefaultAsync(p => p.OrgId == Org && p.Id == id.Value)
            : await db.AgentAssignmentPools.FirstOrDefaultAsync(p => p.OrgId == Org && p.Code == code);

        if (pool is null)
        {
            pool = new AgentAssignmentPool { OrgId = Org, Code = code, CreatedAt = DateTime.Now };
            db.AgentAssignmentPools.Add(pool);
        }

        pool.Code = code;
        pool.Name = dto.Name.Trim();
        pool.DealerCode = string.IsNullOrWhiteSpace(dto.DealerCode) ? "VN001" : dto.DealerCode.Trim().ToUpperInvariant();
        pool.TargetType = string.IsNullOrWhiteSpace(dto.TargetType) ? "AdvisorAndBay" : dto.TargetType.Trim();
        pool.Strategy = string.IsNullOrWhiteSpace(dto.Strategy) ? "WeightedRoundRobin" : dto.Strategy.Trim();
        pool.RespectBufferMinutes = dto.RespectBufferMinutes;
        pool.DefaultBufferMinutes = Math.Clamp(dto.DefaultBufferMinutes, 0, 120);
        pool.MaxConcurrentLoad = Math.Clamp(dto.MaxConcurrentLoad, 1, 20);
        pool.WeightsJson = JsonSerializer.Serialize(dto.Weights ?? [], JsonOpts);
        pool.Active = dto.Active;
        pool.UpdatedAt = DateTime.Now;

        await db.SaveChangesAsync();
        return pool;
    }

    public async Task<bool> DeleteAssignmentPolicyAsync(long id)
    {
        var pool = await db.AgentAssignmentPools.FirstOrDefaultAsync(p => p.OrgId == Org && p.Id == id);
        if (pool is null) return false;
        db.AgentAssignmentPools.Remove(pool);
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<RoundRobinPickResult> PickNextAsync(RoundRobinNextDto dto)
    {
        var dealer = string.IsNullOrWhiteSpace(dto.DealerCode) ? "VN001" : dto.DealerCode.Trim().ToUpperInvariant();
        AgentAssignmentPool? pool = null;

        if (dto.PolicyId is > 0)
            pool = await db.AgentAssignmentPools.FirstOrDefaultAsync(p => p.OrgId == Org && p.Id == dto.PolicyId.Value);
        else if (!string.IsNullOrWhiteSpace(dto.PolicyCode))
        {
            var pc = dto.PolicyCode.Trim().ToUpperInvariant();
            pool = await db.AgentAssignmentPools.FirstOrDefaultAsync(p => p.OrgId == Org && p.Code == pc);
        }

        pool ??= await db.AgentAssignmentPools
            .Where(p => p.OrgId == Org && p.Active && p.DealerCode == dealer)
            .OrderBy(p => p.Id)
            .FirstOrDefaultAsync()
            ?? await db.AgentAssignmentPools
                .Where(p => p.OrgId == Org && p.Active)
                .OrderBy(p => p.Id)
                .FirstOrDefaultAsync();

        ServiceCatalog? catalog = null;
        if (!string.IsNullOrWhiteSpace(dto.ServiceCode))
        {
            var sc = dto.ServiceCode.Trim().ToUpperInvariant();
            catalog = await db.ServiceCatalogs.AsNoTracking().FirstOrDefaultAsync(s => s.OrgId == Org && s.ServiceCode == sc);
        }

        var start = dto.PreferredAt ?? DateTime.Today.AddDays(1).AddHours(9);
        var estMin = dto.EstimatedMinutes is > 0 ? dto.EstimatedMinutes.Value : catalog?.StdDurationMinutes ?? 60;
        var respectBuffer = pool?.RespectBufferMinutes ?? true;
        var bufMin = respectBuffer ? (dto.BufferMinutes ?? catalog?.BufferMinutes ?? pool?.DefaultBufferMinutes ?? 15) : 0;
        var end = start.AddMinutes(Math.Max(15, estMin) + Math.Max(0, bufMin));

        var dayStart = start.Date;
        var dayEnd = dayStart.AddDays(1);
        var activeStatuses = new[]
        {
            ApptStatus.Requested, ApptStatus.Confirmed, ApptStatus.CheckedIn,
            ApptStatus.AssignedBayAndTech, ApptStatus.InService, ApptStatus.QualityCheck, ApptStatus.ReadyForPickup
        };

        var dayAppts = await db.Appointments.AsNoTracking()
            .Where(a => a.OrgId == Org && a.PreferredAt >= dayStart.AddDays(-1) && a.PreferredAt < dayEnd.AddDays(1)
                        && activeStatuses.Contains(a.Status))
            .ToListAsync();

        var bays = await db.ServiceBays.AsNoTracking()
            .Where(b => b.OrgId == Org && b.Active)
            .ToListAsync();

        var blocks = await db.CalendarBlocks.AsNoTracking()
            .Where(blk => blk.OrgId == Org && blk.Active && blk.DealerCode == dealer && blk.StartDateTime < end && blk.EndDateTime > start)
            .ToListAsync();

        List<PoolMemberWeightDto> members = pool is not null
            ? DeserializeList<PoolMemberWeightDto>(pool.WeightsJson)
            : [];

        if (members.Count == 0)
        {
            var advisors = await db.ServiceAdvisors.AsNoTracking()
                .Where(a => a.OrgId == Org && a.Active && a.DealerCode == dealer)
                .OrderBy(a => a.Code)
                .ToListAsync();
            var readyBays = bays.Where(b => b.DealerCode == dealer && b.MaintenanceStatus == "Ready").OrderBy(b => b.SortOrder).ToList();
            var engineers = await db.Engineers.AsNoTracking().Where(e => e.OrgId == Org && e.Active && e.DealerCode == dealer).OrderBy(e => e.Code).ToListAsync();

            if (advisors.Count == 0 && readyBays.Count == 0)
                throw new InvalidOperationException($"Không có Cố vấn hoặc Khoang khả dụng tại chi nhánh {dealer}.");

            int count = Math.Max(advisors.Count, 1);
            for (int i = 0; i < count; i++)
            {
                var adv = advisors.Count > 0 ? advisors[i % advisors.Count] : null;
                var bay = readyBays.Count > 0 ? readyBays[i % readyBays.Count] : null;
                var eng = engineers.Count > 0 ? engineers[i % engineers.Count] : null;
                members.Add(new PoolMemberWeightDto(
                    MemberCode: adv?.Code ?? bay?.Code ?? $"SLOT-{i + 1}",
                    MemberName: adv?.FullName ?? bay?.Name ?? $"Tài nguyên {i + 1}",
                    MemberType: "Advisor",
                    Weight: 1,
                    BayCode: bay?.Code,
                    EngineerCode: eng?.Code,
                    EngineerName: eng?.Name,
                    BayGroup: bay?.BayGroup,
                    SkillTag: eng?.Skill,
                    MaxLoad: adv?.MaxConcurrentCheckIns ?? 3,
                    Active: true));
            }
        }

        // Build Weighted Ring Sequence (Smooth Weighted Round-Robin expansion)
        var evaluations = new List<RoundRobinCandidateReport>();
        var eligibleEntries = new List<(PoolMemberWeightDto Member, int WindowLoad, int DayLoad, double Score)>();

        foreach (var m in members)
        {
            if (!m.Active || m.Weight <= 0)
            {
                evaluations.Add(new RoundRobinCandidateReport(m.MemberCode, m.MemberName, m.BayCode, m.EngineerCode, m.EngineerName, m.Weight, 0, 0, false, "Đang tạm ngưng hoặc trọng số = 0", 0));
                continue;
            }

            var windowAppts = dayAppts.Where(a => IntervalsOverlap(start, end, a.PreferredAt, PlannedEnd(a))).ToList();
            var advisorWindowLoad = windowAppts.Count(a => string.Equals(a.AdvisorName, m.MemberName, StringComparison.OrdinalIgnoreCase));
            var dayLoad = dayAppts.Count(a => a.PreferredAt.Date == start.Date &&
                (string.Equals(a.AdvisorName, m.MemberName, StringComparison.OrdinalIgnoreCase)
                 || (!string.IsNullOrWhiteSpace(m.BayCode) && string.Equals(a.BayCode, m.BayCode, StringComparison.OrdinalIgnoreCase))));

            string? exclusion = null;
            var maxCap = Math.Min(m.MaxLoad > 0 ? m.MaxLoad : 4, pool?.MaxConcurrentLoad ?? 4);

            if (advisorWindowLoad >= maxCap)
                exclusion = $"Quá tải khung giờ ({advisorWindowLoad}/{maxCap} ca)";

            // Check bay availability & buffer overlap
            if (exclusion is null && !string.IsNullOrWhiteSpace(m.BayCode))
            {
                var bay = bays.FirstOrDefault(b => string.Equals(b.Code, m.BayCode, StringComparison.OrdinalIgnoreCase));
                if (bay is not null)
                {
                    if (!string.Equals(bay.MaintenanceStatus, "Ready", StringComparison.OrdinalIgnoreCase))
                        exclusion = $"Khoang {bay.Code} trạng thái {bay.MaintenanceStatus}";
                    else if (blocks.Any(blk => blk.BlockScope == "Toàn xưởng" || string.Equals(blk.BayCode, bay.Code, StringComparison.OrdinalIgnoreCase)))
                        exclusion = $"Khoang {bay.Code} đang bị chặn lịch bảo trì";
                    else
                    {
                        var bayWindowCount = windowAppts.Count(a => string.Equals(a.BayCode, bay.Code, StringComparison.OrdinalIgnoreCase));
                        if (bayWindowCount >= Math.Max(1, bay.CapacityPerSlot))
                            exclusion = $"Khoang {bay.Code} kín chỗ khung {start:HH:mm}–{end:HH:mm} (+{bufMin}p buffer)";
                    }
                }
            }

            // Check engineer conflict if specified
            if (exclusion is null && !string.IsNullOrWhiteSpace(m.EngineerName))
            {
                var engConflict = windowAppts.Any(a =>
                    string.Equals(a.Engineer, m.EngineerName, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(a.Engineer, m.EngineerCode, StringComparison.OrdinalIgnoreCase));
                if (engConflict)
                    exclusion = $"KTV {m.EngineerName} bận khung {start:HH:mm}–{end:HH:mm}";
            }

            // Skill / BayGroup preference bonus
            double matchBonus = 1.0;
            if (!string.IsNullOrWhiteSpace(dto.BayGroup) && string.Equals(m.BayGroup, dto.BayGroup, StringComparison.OrdinalIgnoreCase))
                matchBonus += 0.4;
            if (!string.IsNullOrWhiteSpace(catalog?.RequiredSkillTag) && !string.IsNullOrWhiteSpace(m.SkillTag)
                && m.SkillTag.Contains(catalog.RequiredSkillTag, StringComparison.OrdinalIgnoreCase))
                matchBonus += 0.35;

            var score = Math.Round((m.Weight * matchBonus) / (1.0 + advisorWindowLoad * 0.8 + dayLoad * 0.25), 3);
            evaluations.Add(new RoundRobinCandidateReport(m.MemberCode, m.MemberName, m.BayCode, m.EngineerCode, m.EngineerName, m.Weight, advisorWindowLoad, dayLoad, exclusion is null, exclusion, score));

            if (exclusion is null)
                eligibleEntries.Add((m, advisorWindowLoad, dayLoad, score));
        }

        if (eligibleEntries.Count == 0)
            throw new InvalidOperationException("Không còn Cố vấn / Khoang / KTV trống phù hợp trong khung giờ (bao gồm bufferMinutes).");

        // Build deterministic weighted ring across eligible candidates
        var weightedRing = new List<PoolMemberWeightDto>();
        foreach (var entry in eligibleEntries)
        {
            var weightUnits = Math.Clamp(entry.Member.Weight, 1, 10);
            for (int w = 0; w < weightUnits; w++)
                weightedRing.Add(entry.Member);
        }

        PoolMemberWeightDto chosen;
        int currentCursor = pool?.CursorIndex ?? 0;
        int nextCursor = currentCursor;
        string strategy = pool?.Strategy ?? "WeightedRoundRobin";
        string selectionReason;

        if (string.Equals(strategy, "LeastLoad", StringComparison.OrdinalIgnoreCase))
        {
            var best = eligibleEntries
                .OrderBy(e => e.WindowLoad)
                .ThenBy(e => e.DayLoad)
                .ThenByDescending(e => e.Score)
                .First();
            chosen = best.Member;
            nextCursor = (currentCursor + 1) % Math.Max(1, weightedRing.Count);
            selectionReason = $"LeastLoad: {chosen.MemberName} tải thấp nhất ({best.WindowLoad} ca khung giờ, {best.DayLoad} ca ngày).";
        }
        else if (string.Equals(strategy, "SkillMatch", StringComparison.OrdinalIgnoreCase))
        {
            var best = eligibleEntries
                .OrderByDescending(e => e.Score)
                .ThenBy(e => e.WindowLoad)
                .First();
            chosen = best.Member;
            nextCursor = (currentCursor + 1) % Math.Max(1, weightedRing.Count);
            selectionReason = $"SkillMatch: {chosen.MemberName} đạt điểm phù hợp cao nhất ({best.Score}).";
        }
        else
        {
            // WeightedRoundRobin: pick from ring at cursor, preferring minimum window load if heavily skewed
            var ringIndex = ((currentCursor % weightedRing.Count) + weightedRing.Count) % weightedRing.Count;
            var ringPick = weightedRing[ringIndex];
            var minWindowLoad = eligibleEntries.Min(e => e.WindowLoad);
            var ringPickLoad = eligibleEntries.First(e => e.Member.MemberCode == ringPick.MemberCode).WindowLoad;

            if (ringPickLoad > minWindowLoad + 1)
            {
                // Load-balanced safety guard when one weighted member already has >1 more active load in same window
                var balanced = eligibleEntries.OrderBy(e => e.WindowLoad).ThenByDescending(e => e.Score).First();
                chosen = balanced.Member;
                selectionReason = $"WeightedRoundRobin + LoadBalance: Chuyển sang {chosen.MemberName} (tải {balanced.WindowLoad}) thay vì {ringPick.MemberName} (tải {ringPickLoad}).";
            }
            else
            {
                chosen = ringPick;
                selectionReason = $"WeightedRoundRobin (Cursor #{ringIndex}/{weightedRing.Count}, weight={chosen.Weight}): chọn {chosen.MemberName}.";
            }
            nextCursor = (ringIndex + 1) % weightedRing.Count;
        }

        // Fallback compatible bay if member doesn't have one bound
        var selectedBay = chosen.BayCode;
        if (string.IsNullOrWhiteSpace(selectedBay))
        {
            var fallbackBay = bays.FirstOrDefault(b =>
                b.DealerCode == dealer && b.MaintenanceStatus == "Ready"
                && (string.IsNullOrWhiteSpace(dto.BayType) || string.Equals(b.BayType, dto.BayType, StringComparison.OrdinalIgnoreCase))
                && dayAppts.Count(a => a.BayCode == b.Code && IntervalsOverlap(start, end, a.PreferredAt, PlannedEnd(a))) < Math.Max(1, b.CapacityPerSlot));
            selectedBay = fallbackBay?.Code;
        }

        if (pool is not null && dto.CommitCursor)
        {
            pool.CursorIndex = nextCursor;
            pool.LastAssignedCode = chosen.MemberCode;
            pool.TotalAssignedCount += 1;
            pool.UpdatedAt = DateTime.Now;
            await db.SaveChangesAsync();
        }

        return new RoundRobinPickResult(
            PolicyId: pool?.Id ?? 0,
            PolicyCode: pool?.Code ?? $"AUTO-{dealer}",
            Strategy: strategy,
            DealerCode: dealer,
            WindowStart: start,
            WindowEnd: end,
            EstimatedMinutes: estMin,
            BufferMinutes: bufMin,
            SelectedAdvisorCode: chosen.MemberCode,
            SelectedAdvisorName: chosen.MemberName,
            SelectedBayCode: selectedBay,
            SelectedEngineerCode: chosen.EngineerCode,
            SelectedEngineerName: chosen.EngineerName,
            NextCursorIndex: nextCursor,
            SelectionReason: selectionReason,
            CandidatesEvaluated: evaluations);
    }

    // ===== 3. NO-SHOW AUTO-RECOVERY =====

    public async Task<object?> MarkNoShowAsync(string idOrCode, MarkNoShowDto? dto, string actor)
    {
        Appointment? appt = null;
        if (long.TryParse(idOrCode, out var numId))
            appt = await db.Appointments.FirstOrDefaultAsync(a => a.OrgId == Org && a.Id == numId);
        if (appt is null)
        {
            var key = idOrCode.Trim().ToUpperInvariant();
            appt = await db.Appointments.FirstOrDefaultAsync(a => a.OrgId == Org && a.Code == key);
        }

        if (appt is null) return null;
        if (appt.Status is not (ApptStatus.Requested or ApptStatus.Waitlisted or ApptStatus.Confirmed))
            throw new InvalidOperationException($"Lịch {appt.Code} đang ở trạng thái {appt.Status}, không thể đánh dấu No-Show.");

        var prevStatus = appt.Status.ToString();
        var freedBay = appt.BayCode;
        var reason = string.IsNullOrWhiteSpace(dto?.Reason) ? "Khách không đến theo giờ hẹn (No-Show Auto-Recovery)" : dto!.Reason!.Trim();
        var reasonCode = string.IsNullOrWhiteSpace(dto?.ReasonCode) ? "NOSHOW-TIMEOUT" : dto!.ReasonCode!.Trim();
        var channel = string.IsNullOrWhiteSpace(dto?.Channel) ? "ZNS+SMS" : dto!.Channel!.Trim();
        var validityHours = Math.Clamp(dto?.ValidityHours ?? 48, 4, 168);
        var offerNote = string.IsNullOrWhiteSpace(dto?.OfferNote)
            ? $"Miễn phí kiểm tra 20 hạng mục + ưu tiên giữ khoang khi đặt lại trong {validityHours}h"
            : dto!.OfferNote!.Trim();

        appt.Status = ApptStatus.NoShow;
        appt.CancelReason = reason;
        appt.ReasonCode = reasonCode;
        appt.FaultAttribution = "Khách hàng";
        if (appt.DepositStatus == "Held")
            appt.DepositStatus = "Forfeited";

        var cv = await db.CustomerVehicles.FirstOrDefaultAsync(x => x.OrgId == Org && x.Phone == appt.Phone);
        if (cv != null) cv.NoShowCount += 1;

        // Emit waitlist recovery offers for same dealer & date (or waiting queue)
        var waitlistCandidates = await db.WaitlistEntries
            .Where(w => w.OrgId == Org && w.Status == "Waiting" && w.DealerCode == appt.DealerCode)
            .OrderBy(w => w.Priority)
            .ThenBy(w => w.CreatedAt)
            .Take(3)
            .ToListAsync();

        var offeredCodes = new List<string>();
        foreach (var w in waitlistCandidates)
        {
            w.Status = "Offered";
            w.OfferedAt = DateTime.Now;
            offeredCodes.Add(w.Code);

            db.NotificationQueueItems.Add(new NotificationQueueItem
            {
                OrgId = Org,
                Code = "NTF" + DateTime.Now.ToString("yyMMddHHmmss") + Guid.NewGuid().ToString("N")[..6].ToUpperInvariant(),
                Channel = "ZNS",
                NotificationType = "WaitlistOffer",
                RecipientName = w.CustomerName,
                Phone = w.Phone,
                RefEntityCode = w.Code,
                DealerCode = w.DealerCode,
                TemplateCode = "ZNS-WAITLIST-OFFER",
                PayloadText = $"Xưởng {appt.DealerCode} vừa trống khoang {freedBay ?? "Express"} lúc {appt.PreferredAt:HH:mm dd/MM}. Phản hồi để nhận slot ngay.",
                ScheduledAt = DateTime.Now,
                Status = "Queued"
            });
        }

        // Create NoShowRecovery record with RescheduleToken
        var token = $"NSR-{appt.Code}-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";
        var recoveryLink = $"https://booking.vinacore.vn/r/{token}";
        var recoveryCode = $"RCV-{DateTime.Now:yyMMdd}-{Guid.NewGuid().ToString("N")[..4].ToUpperInvariant()}";

        var recovery = await db.NoShowRecoveries.FirstOrDefaultAsync(r => r.OrgId == Org && r.AppointmentCode == appt.Code && r.Status != "Rescheduled");
        if (recovery is null)
        {
            recovery = new NoShowRecovery
            {
                OrgId = Org,
                RecoveryCode = recoveryCode,
                AppointmentId = appt.Id,
                AppointmentCode = appt.Code,
                CustomerName = appt.CustomerName,
                Phone = appt.Phone,
                Plate = appt.Plate,
                DealerCode = appt.DealerCode,
                FreedBayCode = freedBay,
                ScheduledAt = appt.PreferredAt,
                RescheduleToken = token,
                RescheduleLink = recoveryLink,
                Channel = channel,
                OfferNote = offerNote,
                WaitlistOfferedCount = offeredCodes.Count,
                OfferedWaitlistCodes = string.Join(",", offeredCodes),
                Status = "RecoverySent",
                ExpiresAt = DateTime.Now.AddHours(validityHours),
                CreatedAt = DateTime.Now
            };
            db.NoShowRecoveries.Add(recovery);
        }
        else
        {
            recovery.Channel = channel;
            recovery.OfferNote = offerNote;
            recovery.WaitlistOfferedCount += offeredCodes.Count;
            recovery.Status = "RecoverySent";
            recovery.ExpiresAt = DateTime.Now.AddHours(validityHours);
        }

        // Queue recovery notification for the No-Show customer
        db.NotificationQueueItems.Add(new NotificationQueueItem
        {
            OrgId = Org,
            Code = "NTF" + DateTime.Now.ToString("yyMMddHHmmss") + Guid.NewGuid().ToString("N")[..6].ToUpperInvariant(),
            Channel = channel.Contains("SMS", StringComparison.OrdinalIgnoreCase) ? "SMS" : "ZNS",
            NotificationType = "NoShowRecovery",
            RecipientName = appt.CustomerName,
            Phone = appt.Phone,
            RefEntityCode = appt.Code,
            DealerCode = appt.DealerCode,
            TemplateCode = "ZNS-NOSHOW-RECOVER",
            PayloadText = $"Quý khách {appt.CustomerName} vừa lỡ hẹn {appt.Code} ({appt.Plate ?? "xe"}). Đặt lại lịch ưu tiên tại {recovery.RescheduleLink}. {offerNote}",
            ScheduledAt = DateTime.Now,
            Status = "Queued"
        });

        db.BookingAuditLogs.Add(new BookingAuditLog
        {
            OrgId = Org,
            EntityType = "Appointment",
            EntityCode = appt.Code,
            Action = "MarkNoShowRecovery",
            FromStatus = prevStatus,
            ToStatus = ApptStatus.NoShow.ToString(),
            Actor = dto?.Actor ?? actor,
            Reason = reasonCode,
            Detail = $"{reason} · Token: {recovery.RescheduleToken} · Waitlist mời: {offeredCodes.Count}",
            CreatedAt = DateTime.Now
        });

        await db.SaveChangesAsync();

        if (noShowStore is not null)
        {
            try
            {
                await noShowStore.RecordNoShowCaseFromBookingAsync(
                    appt.Code, appt.CustomerName, appt.Phone, appt.Plate, appt.DealerCode,
                    appt.ServiceType, appt.PreferredAt, freedBay, reason, appt.EstimatedCost,
                    channel, recovery.RescheduleLink, offerNote, dto?.Actor ?? actor, CancellationToken.None);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceWarning("NoShowStore sync skipped: {0}", ex.Message);
            }
        }

        return new
        {
            appointment = new
            {
                appt.Id,
                appt.Code,
                status = appt.Status.ToString(),
                statusText = ExportService.StatusLabel(appt.Status),
                freedBayCode = freedBay
            },
            recovery = new
            {
                recovery.Id,
                recovery.RecoveryCode,
                recovery.RescheduleToken,
                recovery.RescheduleLink,
                recovery.Channel,
                recovery.OfferNote,
                recovery.Status,
                recovery.ExpiresAt,
                recovery.WaitlistOfferedCount
            },
            waitlistOffers = waitlistCandidates.Select(w => new { w.Id, w.Code, w.CustomerName, w.Phone, w.Priority, w.Status }).ToList(),
            notificationsQueued = 1 + offeredCodes.Count
        };
    }

    public async Task<object> ListNoShowRecoveriesAsync(string? status, int page = 1, int pageSize = 25)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = db.NoShowRecoveries.AsNoTracking().Where(r => r.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(status) && !status.Equals("all", StringComparison.OrdinalIgnoreCase))
            query = query.Where(r => r.Status == status.Trim());

        var total = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        var items = await query.OrderByDescending(r => r.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new { items, total, page, pageSize, totalPages };
    }

    public async Task<object?> RescheduleByTokenAsync(string token, TokenRescheduleDto dto, string actor)
    {
        var cleanToken = token.Trim();
        var rec = await db.NoShowRecoveries.FirstOrDefaultAsync(r => r.OrgId == Org && r.RescheduleToken == cleanToken);
        if (rec is null) return null;
        if (rec.Status == "Rescheduled")
            throw new InvalidOperationException("Token đặt lại lịch này đã được sử dụng trước đó.");
        if (rec.ExpiresAt < DateTime.Now)
            throw new InvalidOperationException("Link đặt lại lịch đã hết hạn.");
        if (dto.NewPreferredAt < DateTime.Now)
            throw new InvalidOperationException("Giờ hẹn mới đã qua, chọn thời gian khác.");

        var appt = await db.Appointments.FirstOrDefaultAsync(a => a.OrgId == Org && a.Code == rec.AppointmentCode);
        if (appt is null) return null;

        var chosenBay = dto.BayCode?.Trim().ToUpperInvariant();
        var chosenEng = dto.Engineer?.Trim();
        var chosenAdvisor = dto.AdvisorName?.Trim() ?? appt.AdvisorName;

        if (string.IsNullOrWhiteSpace(chosenBay))
        {
            try
            {
                var rr = await PickNextAsync(new RoundRobinNextDto(
                    DealerCode: appt.DealerCode,
                    ServiceCode: appt.ServiceCode,
                    PreferredAt: dto.NewPreferredAt,
                    EstimatedMinutes: appt.EstimatedMinutes,
                    BufferMinutes: appt.BufferMinutes,
                    CommitCursor: true));
                chosenBay = rr.SelectedBayCode;
                chosenEng ??= rr.SelectedEngineerName;
                chosenAdvisor ??= rr.SelectedAdvisorName;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceWarning("Reschedule RoundRobin bay pick skipped: {0}", ex.Message);
            }
        }

        chosenBay ??= appt.BayCode;
        if (chosenBay is not null)
        {
            var newEnd = dto.NewPreferredAt.AddMinutes(Math.Max(15, appt.EstimatedMinutes) + Math.Max(0, appt.BufferMinutes));
            var bay = await db.ServiceBays.AsNoTracking().FirstOrDefaultAsync(b => b.OrgId == Org && b.Code == chosenBay && b.Active)
                ?? throw new InvalidOperationException($"Không tìm thấy khoang {chosenBay}.");
            var near = await db.Appointments.AsNoTracking()
                .Where(a => a.OrgId == Org && a.BayCode == chosenBay && a.Id != appt.Id
                            && a.PreferredAt >= dto.NewPreferredAt.Date.AddDays(-1) && a.PreferredAt < dto.NewPreferredAt.Date.AddDays(2)
                            && a.Status != ApptStatus.Done && a.Status != ApptStatus.Cancelled && a.Status != ApptStatus.NoShow && a.Status != ApptStatus.Rescheduled)
                .ToListAsync();
            if (near.Count(a => IntervalsOverlap(dto.NewPreferredAt, newEnd, a.PreferredAt, PlannedEnd(a))) >= Math.Max(1, bay.CapacityPerSlot))
                throw new InvalidOperationException($"Khoang {chosenBay} đã kín lịch lúc {dto.NewPreferredAt:HH:mm dd/MM}.");
        }

        appt.PreferredAt = dto.NewPreferredAt;
        appt.PlannedEndAt = dto.NewPreferredAt.AddMinutes(appt.EstimatedMinutes + appt.BufferMinutes);
        appt.BayCode = chosenBay ?? appt.BayCode;
        appt.Engineer = chosenEng ?? appt.Engineer;
        appt.AdvisorName = chosenAdvisor;
        appt.RescheduleCount += 1;
        appt.Status = ApptStatus.Confirmed;
        appt.ConfirmedAt = DateTime.Now;
        if (!string.IsNullOrWhiteSpace(dto.Note))
            appt.Note = $"{appt.Note} [Khôi phục No-Show: {dto.Note.Trim()}]".Trim();

        rec.Status = "Rescheduled";
        rec.RecoveredAt = DateTime.Now;

        db.BookingAuditLogs.Add(new BookingAuditLog
        {
            OrgId = Org,
            EntityType = "Appointment",
            EntityCode = appt.Code,
            Action = "TokenReschedule",
            FromStatus = ApptStatus.NoShow.ToString(),
            ToStatus = ApptStatus.Confirmed.ToString(),
            Actor = actor,
            Reason = "NOSHOW-RECOVERY",
            Detail = $"Đặt lại lịch từ Token {rec.RescheduleToken} sang {dto.NewPreferredAt:dd/MM/yyyy HH:mm} (Khoang: {appt.BayCode ?? "—"})",
            CreatedAt = DateTime.Now
        });

        await db.SaveChangesAsync();

        if (noShowStore is not null)
        {
            try { await noShowStore.MarkCaseRescheduledByBookingAsync(appt.Code, dto.NewPreferredAt, actor, CancellationToken.None); }
            catch { /* non-blocking */ }
        }

        return new
        {
            recoveryCode = rec.RecoveryCode,
            status = rec.Status,
            recoveredAt = rec.RecoveredAt,
            appointment = new
            {
                appt.Code,
                status = appt.Status.ToString(),
                statusText = ExportService.StatusLabel(appt.Status),
                appt.PreferredAt,
                appt.BayCode,
                appt.Engineer,
                appt.AdvisorName
            }
        };
    }

    // ===== 4. SLA BREACH ESCALATION & AUTOMATION RULES =====

    public async Task<object> ListAutomationRulesAsync(string? ruleType)
    {
        var query = db.AutomationRules.AsNoTracking().Where(r => r.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(ruleType) && !ruleType.Equals("all", StringComparison.OrdinalIgnoreCase))
            query = query.Where(r => r.RuleType == ruleType.Trim());

        var items = await query.OrderBy(r => r.Priority).ThenBy(r => r.Code).ToListAsync();
        var activeBreaches = await db.SlaEscalationLogs.AsNoTracking()
            .CountAsync(x => x.OrgId == Org && x.Status == "Escalated");

        return new { items, total = items.Count, activeBreaches };
    }

    public async Task<AutomationRule> UpsertAutomationRuleAsync(UpsertAutomationRuleDto dto, long? id = null)
    {
        var code = dto.Code.Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(dto.Name))
            throw new InvalidOperationException("Cần nhập mã quy tắc (Code) và tên quy tắc (Name).");

        AutomationRule? rule = id.HasValue
            ? await db.AutomationRules.FirstOrDefaultAsync(r => r.OrgId == Org && r.Id == id.Value)
            : await db.AutomationRules.FirstOrDefaultAsync(r => r.OrgId == Org && r.Code == code);

        if (rule is null)
        {
            rule = new AutomationRule { OrgId = Org, Code = code, CreatedAt = DateTime.Now };
            db.AutomationRules.Add(rule);
        }

        rule.Code = code;
        rule.Name = dto.Name.Trim();
        rule.Description = dto.Description?.Trim();
        rule.RuleType = string.IsNullOrWhiteSpace(dto.RuleType) ? "SlaEscalation" : dto.RuleType.Trim();
        rule.TriggerEvent = string.IsNullOrWhiteSpace(dto.TriggerEvent) ? "SlaBreach" : dto.TriggerEvent.Trim();
        rule.TargetStatus = string.IsNullOrWhiteSpace(dto.TargetStatus) ? "Requested" : dto.TargetStatus.Trim();
        rule.SlaThresholdMinutes = Math.Clamp(dto.SlaThresholdMinutes, 1, 10080);
        rule.ConditionJson = string.IsNullOrWhiteSpace(dto.ConditionJson) ? "{}" : dto.ConditionJson;
        rule.ActionType = string.IsNullOrWhiteSpace(dto.ActionType) ? "EscalateAndNotify" : dto.ActionType.Trim();
        rule.EscalateToRole = string.IsNullOrWhiteSpace(dto.EscalateToRole) ? "Quản đốc Xưởng" : dto.EscalateToRole.Trim();
        rule.NotifyChannel = string.IsNullOrWhiteSpace(dto.NotifyChannel) ? "ZNS+SMS" : dto.NotifyChannel.Trim();
        rule.ActionConfigJson = string.IsNullOrWhiteSpace(dto.ActionConfigJson) ? "{}" : dto.ActionConfigJson;
        rule.Priority = Math.Clamp(dto.Priority, 1, 100);
        rule.Active = dto.Active;
        rule.UpdatedAt = DateTime.Now;

        await db.SaveChangesAsync();
        return rule;
    }

    public async Task<bool> DeleteAutomationRuleAsync(long id)
    {
        var rule = await db.AutomationRules.FirstOrDefaultAsync(r => r.OrgId == Org && r.Id == id);
        if (rule is null) return false;
        db.AutomationRules.Remove(rule);
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<object?> DryRunAutomationRuleAsync(long id)
    {
        var rule = await db.AutomationRules.AsNoTracking().FirstOrDefaultAsync(r => r.OrgId == Org && r.Id == id);
        if (rule is null) return null;

        var now = DateTime.Now;
        var matches = await EvaluateRuleMatchesAsync(rule, now);

        return new
        {
            ruleId = rule.Id,
            ruleCode = rule.Code,
            ruleName = rule.Name,
            ruleType = rule.RuleType,
            targetStatus = rule.TargetStatus,
            slaThresholdMinutes = rule.SlaThresholdMinutes,
            dryRun = true,
            evaluatedAtUtc = DateTime.UtcNow,
            matchedCount = matches.Count,
            wouldEscalateCount = matches.Count,
            matches
        };
    }

    public async Task<object> ListSlaEscalationsAsync(string? status, int page = 1, int pageSize = 25)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = db.SlaEscalationLogs.AsNoTracking().Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(status) && !status.Equals("all", StringComparison.OrdinalIgnoreCase))
            query = query.Where(x => x.Status == status.Trim());

        var total = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        var items = await query
            .OrderBy(x => x.Status == "Escalated" ? 0 : 1)
            .ThenByDescending(x => x.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        var summary = new
        {
            escalated = await db.SlaEscalationLogs.AsNoTracking().CountAsync(x => x.OrgId == Org && x.Status == "Escalated"),
            acknowledged = await db.SlaEscalationLogs.AsNoTracking().CountAsync(x => x.OrgId == Org && x.Status == "Acknowledged"),
            resolved = await db.SlaEscalationLogs.AsNoTracking().CountAsync(x => x.OrgId == Org && x.Status == "Resolved")
        };

        return new { items, total, page, pageSize, totalPages, summary };
    }

    public async Task<object?> AcknowledgeSlaEscalationAsync(long id, string actor)
    {
        var log = await db.SlaEscalationLogs.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (log is null) return null;
        log.Status = "Acknowledged";
        log.ResolvedAt = DateTime.Now;
        db.BookingAuditLogs.Add(new BookingAuditLog
        {
            OrgId = Org,
            EntityType = log.EntityType,
            EntityCode = log.EntityCode,
            Action = "AcknowledgeSlaBreach",
            FromStatus = "Escalated",
            ToStatus = "Acknowledged",
            Actor = actor,
            Reason = log.RuleCode,
            Detail = $"Đã xác nhận xử lý cảnh báo SLA ({log.OverdueMinutes}p > {log.SlaThresholdMinutes}p)",
            CreatedAt = DateTime.Now
        });
        await db.SaveChangesAsync();
        return log;
    }

    public async Task<object> ScanAndEscalateSlaBreachesAsync(CancellationToken ct = default)
    {
        var now = DateTime.Now;
        var rules = await db.AutomationRules
            .Where(r => r.OrgId == Org && r.Active && r.RuleType == "SlaEscalation")
            .OrderBy(r => r.Priority)
            .ToListAsync(ct);

        var openKeys = (await db.SlaEscalationLogs.AsNoTracking()
            .Where(x => x.OrgId == Org && x.Status == "Escalated")
            .Select(x => new { x.EntityCode, x.RuleCode })
            .ToListAsync(ct))
            .Select(x => $"{x.EntityCode}|{x.RuleCode}")
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var newLogs = new List<SlaEscalationLog>();
        foreach (var rule in rules)
        {
            var matches = await EvaluateRuleMatchesAsync(rule, now, ct);
            if (matches.Count > 0)
            {
                rule.LastRunAt = now;
                rule.ExecutionCount += matches.Count;
            }

            foreach (var m in matches)
            {
                var key = $"{m.EntityCode}|{rule.Code}";
                if (openKeys.Contains(key)) continue;

                var log = new SlaEscalationLog
                {
                    OrgId = Org,
                    RuleCode = rule.Code,
                    RuleName = rule.Name,
                    EntityType = m.EntityType,
                    EntityCode = m.EntityCode,
                    CustomerName = m.CustomerName,
                    Phone = m.Phone,
                    DealerCode = m.DealerCode,
                    CurrentStatus = m.CurrentStatus,
                    OverdueMinutes = m.OverdueMinutes,
                    SlaThresholdMinutes = rule.SlaThresholdMinutes,
                    EscalateToRole = rule.EscalateToRole,
                    ActionTaken = m.RecommendedAction,
                    Status = "Escalated",
                    CreatedAt = now
                };
                db.SlaEscalationLogs.Add(log);
                newLogs.Add(log);
                openKeys.Add(key);

                db.NotificationQueueItems.Add(new NotificationQueueItem
                {
                    OrgId = Org,
                    Code = "SLA" + DateTime.Now.ToString("yyMMddHHmmss") + Guid.NewGuid().ToString("N")[..5].ToUpperInvariant(),
                    Channel = rule.NotifyChannel.Contains("ZNS", StringComparison.OrdinalIgnoreCase) ? "ZNS" : "SMS",
                    NotificationType = "SlaEscalation",
                    RecipientName = rule.EscalateToRole,
                    Phone = m.Phone,
                    RefEntityCode = m.EntityCode,
                    DealerCode = m.DealerCode,
                    TemplateCode = "SLA-BREACH-ALERT",
                    PayloadText = $"[SLA {rule.Code}] {m.EntityCode} ({m.CustomerName}) trạng thái {m.CurrentStatus} quá hạn {m.OverdueMinutes} phút → Leo thang {rule.EscalateToRole}.",
                    ScheduledAt = now,
                    Status = "Queued"
                });
            }
        }

        await db.SaveChangesAsync(ct);
        return new
        {
            scannedRules = rules.Count,
            newEscalations = newLogs.Count,
            escalations = newLogs.Select(x => new { x.RuleCode, x.EntityCode, x.CustomerName, x.OverdueMinutes, x.EscalateToRole, x.ActionTaken })
        };
    }

    public async Task<object?> GetSlaPolicyEscalationsAsync(long policyId, CancellationToken ct = default)
    {
        var rule = await db.AutomationRules.AsNoTracking()
            .FirstOrDefaultAsync(r => r.OrgId == Org && r.Id == policyId, ct);
        if (rule is null) return null;

        var levels = ParseEscalationLevels(rule);
        var escalations = await db.SlaEscalationLogs.AsNoTracking()
            .Where(x => x.OrgId == Org && x.RuleCode == rule.Code)
            .OrderBy(x => x.Status == "Escalated" ? 0 : 1)
            .ThenByDescending(x => x.CreatedAt)
            .ToListAsync(ct);

        return new
        {
            policy = rule,
            escalationLevels = levels,
            escalations,
            summary = new
            {
                total = escalations.Count,
                escalated = escalations.Count(x => x.Status == "Escalated"),
                acknowledged = escalations.Count(x => x.Status == "Acknowledged"),
                resolved = escalations.Count(x => x.Status == "Resolved")
            }
        };
    }

    public async Task<object?> CreateOrTriggerSlaPolicyEscalationAsync(long policyId, CreateSlaPolicyEscalationDto? dto, string actor, CancellationToken ct = default)
    {
        var rule = await db.AutomationRules
            .FirstOrDefaultAsync(r => r.OrgId == Org && r.Id == policyId, ct);
        if (rule is null) return null;

        var levels = ParseEscalationLevels(rule);
        var configDict = ParseActionConfigDict(rule.ActionConfigJson);
        var levelsUpdated = false;

        if (dto?.EscalationLevels is { Count: > 0 })
        {
            levels = dto.EscalationLevels
                .OrderBy(l => l.Level)
                .Select((l, i) => l with { Level = l.Level > 0 ? l.Level : i + 1, AfterMinutes = Math.Clamp(l.AfterMinutes, 1, 10080) })
                .ToList();
            levelsUpdated = true;
        }
        else if (dto is not null && (dto.AfterMinutes.HasValue || !string.IsNullOrWhiteSpace(dto.EscalateToRole)))
        {
            var lvl = dto.Level ?? (levels.Count + 1);
            var step = new EscalationStepDto(
                Level: lvl,
                AfterMinutes: Math.Clamp(dto.AfterMinutes ?? rule.SlaThresholdMinutes * lvl, 1, 10080),
                EscalateToRole: string.IsNullOrWhiteSpace(dto.EscalateToRole) ? rule.EscalateToRole : dto.EscalateToRole.Trim(),
                NotifyChannel: string.IsNullOrWhiteSpace(dto.NotifyChannel) ? rule.NotifyChannel : dto.NotifyChannel.Trim(),
                ActionType: string.IsNullOrWhiteSpace(dto.ActionType) ? rule.ActionType : dto.ActionType.Trim(),
                Note: dto.Note?.Trim());

            var existingIdx = levels.FindIndex(x => x.Level == lvl);
            if (existingIdx >= 0) levels[existingIdx] = step;
            else levels.Add(step);
            levels = levels.OrderBy(x => x.Level).ToList();
            levelsUpdated = true;
        }

        if (levelsUpdated)
        {
            configDict["escalationLevels"] = levels;
            rule.ActionConfigJson = JsonSerializer.Serialize(configDict, JsonOpts);
            rule.UpdatedAt = DateTime.Now;
        }

        var created = new List<SlaEscalationLog>();
        var now = DateTime.Now;

        if (!string.IsNullOrWhiteSpace(dto?.EntityCode))
        {
            var code = dto.EntityCode.Trim().ToUpperInvariant();
            var appt = await db.Appointments.AsNoTracking().FirstOrDefaultAsync(a => a.OrgId == Org && a.Code == code, ct);
            var targetRole = string.IsNullOrWhiteSpace(dto.EscalateToRole) ? rule.EscalateToRole : dto.EscalateToRole.Trim();
            var overdue = dto.OverdueMinutes ?? Math.Max(rule.SlaThresholdMinutes, appt is not null ? (int)Math.Max(1, (now - appt.PreferredAt).TotalMinutes) : rule.SlaThresholdMinutes);
            var log = new SlaEscalationLog
            {
                OrgId = Org,
                RuleCode = rule.Code,
                RuleName = rule.Name,
                EntityType = "Appointment",
                EntityCode = code,
                CustomerName = dto.CustomerName ?? appt?.CustomerName ?? "Khách hàng SLA",
                Phone = dto.Phone ?? appt?.Phone ?? "",
                DealerCode = dto.DealerCode ?? appt?.DealerCode ?? "VN001",
                CurrentStatus = appt?.Status.ToString() ?? rule.TargetStatus,
                OverdueMinutes = overdue,
                SlaThresholdMinutes = rule.SlaThresholdMinutes,
                EscalateToRole = targetRole,
                ActionTaken = string.IsNullOrWhiteSpace(dto.Note) ? $"Leo thang thủ công tới {targetRole} qua {dto.NotifyChannel ?? rule.NotifyChannel}" : dto.Note.Trim(),
                Status = "Escalated",
                CreatedAt = now
            };
            db.SlaEscalationLogs.Add(log);
            created.Add(log);
            rule.ExecutionCount += 1;
            rule.LastRunAt = now;

            db.BookingAuditLogs.Add(new BookingAuditLog
            {
                OrgId = Org,
                EntityType = "SlaPolicy",
                EntityCode = rule.Code,
                Action = "ManualPolicyEscalation",
                ToStatus = "Escalated",
                Actor = actor,
                Reason = rule.Code,
                Detail = $"Leo thang {code} theo chính sách {rule.Code} tới {targetRole}",
                CreatedAt = now
            });
        }
        else if (dto?.TriggerScan == true || !levelsUpdated)
        {
            var openCodes = (await db.SlaEscalationLogs.AsNoTracking()
                .Where(x => x.OrgId == Org && x.RuleCode == rule.Code && x.Status == "Escalated")
                .Select(x => x.EntityCode)
                .ToListAsync(ct))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var matches = await EvaluateRuleMatchesAsync(rule, now, ct);
            if (matches.Count > 0)
            {
                rule.LastRunAt = now;
                rule.ExecutionCount += matches.Count;
            }
            foreach (var m in matches)
            {
                if (openCodes.Contains(m.EntityCode)) continue;
                var log = new SlaEscalationLog
                {
                    OrgId = Org,
                    RuleCode = rule.Code,
                    RuleName = rule.Name,
                    EntityType = m.EntityType,
                    EntityCode = m.EntityCode,
                    CustomerName = m.CustomerName,
                    Phone = m.Phone,
                    DealerCode = m.DealerCode,
                    CurrentStatus = m.CurrentStatus,
                    OverdueMinutes = m.OverdueMinutes,
                    SlaThresholdMinutes = rule.SlaThresholdMinutes,
                    EscalateToRole = rule.EscalateToRole,
                    ActionTaken = m.RecommendedAction,
                    Status = "Escalated",
                    CreatedAt = now
                };
                db.SlaEscalationLogs.Add(log);
                created.Add(log);
                openCodes.Add(m.EntityCode);
            }
        }

        await db.SaveChangesAsync(ct);

        var detail = await GetSlaPolicyEscalationsAsync(policyId, ct);
        return new
        {
            ok = true,
            policyId = rule.Id,
            policyCode = rule.Code,
            levelsUpdated,
            createdCount = created.Count,
            escalationLevels = levels,
            created,
            detail
        };
    }

    private static Dictionary<string, object> ParseActionConfigDict(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, object>>(json, JsonOpts)
                ?? new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        }
        catch (JsonException ex)
        {
            System.Diagnostics.Trace.TraceWarning("ParseActionConfigDict invalid JSON: {0}", ex.Message);
            return new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        }
    }

    private static List<EscalationStepDto> ParseEscalationLevels(AutomationRule rule)
    {
        if (!string.IsNullOrWhiteSpace(rule.ActionConfigJson))
        {
            try
            {
                using var doc = JsonDocument.Parse(rule.ActionConfigJson);
                if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                    doc.RootElement.TryGetProperty("escalationLevels", out var arr) &&
                    arr.ValueKind == JsonValueKind.Array)
                {
                    var parsed = JsonSerializer.Deserialize<List<EscalationStepDto>>(arr.GetRawText(), JsonOpts);
                    if (parsed is { Count: > 0 }) return parsed.OrderBy(x => x.Level).ToList();
                }
            }
            catch (JsonException ex)
            {
                System.Diagnostics.Trace.TraceWarning("ParseEscalationLevels invalid JSON for {0}: {1}", rule.Code, ex.Message);
            }
        }

        return
        [
            new EscalationStepDto(1, rule.SlaThresholdMinutes, rule.EscalateToRole, rule.NotifyChannel, rule.ActionType, "Cảnh báo SLA cấp 1"),
            new EscalationStepDto(2, rule.SlaThresholdMinutes * 2, "Giám đốc Dịch vụ", "Call+SMS", "EscalateAndNotify", "Leo thang cấp 2 khi chưa phản hồi")
        ];
    }

    private sealed record DryRunMatchDto(
        string EntityType,
        string EntityCode,
        string CustomerName,
        string Phone,
        string DealerCode,
        string CurrentStatus,
        DateTime ReferenceAt,
        int OverdueMinutes,
        string RecommendedAction,
        string EscalateToRole);

    private async Task<List<DryRunMatchDto>> EvaluateRuleMatchesAsync(AutomationRule rule, DateTime now, CancellationToken ct = default)
    {
        var matches = new List<DryRunMatchDto>();
        var threshold = Math.Max(1, rule.SlaThresholdMinutes);
        var targets = (rule.TargetStatus ?? "Requested")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (targets.Contains("Waitlisted") || targets.Contains("Waiting"))
        {
            var waitingRows = await db.WaitlistEntries.AsNoTracking()
                .Where(w => w.OrgId == Org && w.Status == "Waiting")
                .ToListAsync(ct);
            foreach (var w in waitingRows)
            {
                var mins = (int)Math.Floor((now - w.CreatedAt).TotalMinutes);
                if (mins >= threshold)
                {
                    matches.Add(new DryRunMatchDto(
                        "Waitlist", w.Code, w.CustomerName, w.Phone, w.DealerCode,
                        w.Status, w.CreatedAt, mins,
                        $"Đề xuất lấp khoang trống & gửi {rule.NotifyChannel} tới {rule.EscalateToRole}",
                        rule.EscalateToRole));
                }
            }
        }

        var appts = await db.Appointments.AsNoTracking()
            .Where(a => a.OrgId == Org && a.Status != ApptStatus.Done && a.Status != ApptStatus.Cancelled && a.Status != ApptStatus.Rescheduled)
            .ToListAsync(ct);

        foreach (var a in appts)
        {
            var statusStr = a.Status.ToString();
            if (!targets.Contains(statusStr)) continue;

            DateTime baseline = a.Status == ApptStatus.Requested
                ? (a.PreferredAt < a.CreatedAt ? a.PreferredAt : a.CreatedAt)
                : a.PreferredAt;

            var overdue = (int)Math.Floor((now - baseline).TotalMinutes);
            if (overdue < threshold) continue;

            var action = rule.ActionType switch
            {
                "SendZnsOffer" => $"Gửi {rule.NotifyChannel} Token dời lịch & ưu đãi giữ chân",
                "PromoteWaitlist" => $"Mở slot khoang {a.BayCode ?? "trống"} cho Waitlist",
                _ => $"Cảnh báo {rule.EscalateToRole} qua {rule.NotifyChannel}"
            };

            matches.Add(new DryRunMatchDto(
                "Appointment", a.Code, a.CustomerName, a.Phone, a.DealerCode,
                statusStr, baseline, overdue, action, rule.EscalateToRole));
        }

        return matches.OrderByDescending(m => m.OverdueMinutes).ToList();
    }

    private static List<T> DeserializeList<T>(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try { return JsonSerializer.Deserialize<List<T>>(json, JsonOpts) ?? []; }
        catch (JsonException ex)
        {
            System.Diagnostics.Trace.TraceWarning("DeserializeList invalid JSON: {0}", ex.Message);
            return [];
        }
    }
}
