using System.Security.Claims;
using MiniBooking.Services;

namespace MiniBooking.Endpoints;

public static class CrmAutomationEndpoints
{
    public static IEndpointRouteBuilder MapCrmAutomationEndpoints(this IEndpointRouteBuilder app)
    {
        // ---- 1. Pre-Qualification Routing Forms ----
        var routing = app.MapGroup("/api/v1/routing-forms")
            .WithTags("Pre-Qualification Routing Forms")
            .RequireAuthorization();

        routing.MapGet("/", async (string? q, bool? activeOnly, IRoundRobinAndRoutingService svc) =>
            Results.Ok(await svc.ListRoutingFormsAsync(q, activeOnly)));

        routing.MapPost("/", async (UpsertRoutingFormDto dto, IRoundRobinAndRoutingService svc) =>
        {
            try { return Results.Ok(await svc.UpsertRoutingFormAsync(dto)); }
            catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
        });

        routing.MapPut("/{id:long}", async (long id, UpsertRoutingFormDto dto, IRoundRobinAndRoutingService svc) =>
        {
            try { return Results.Ok(await svc.UpsertRoutingFormAsync(dto, id)); }
            catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
        });

        routing.MapDelete("/{id:long}", async (long id, IRoundRobinAndRoutingService svc) =>
            await svc.DeleteRoutingFormAsync(id) ? Results.Ok(new { ok = true }) : Results.NotFound());

        routing.MapPost("/{id:long}/evaluate", async (long id, EvaluateRoutingFormDto dto, IRoundRobinAndRoutingService svc) =>
        {
            try
            {
                var res = await svc.EvaluateRoutingFormAsync(id, dto);
                return res is null ? Results.NotFound(new { id, error = "Không tìm thấy biểu mẫu phân luồng." }) : Results.Ok(res);
            }
            catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
        });

        // ---- 2. Assignment Policies & Weighted Round-Robin ----
        var policies = app.MapGroup("/api/v1/assignment-policies")
            .WithTags("Weighted Round-Robin Assignment Policies")
            .RequireAuthorization();

        policies.MapGet("/", async (string? dealer, IRoundRobinAndRoutingService svc) =>
            Results.Ok(await svc.ListAssignmentPoliciesAsync(dealer)));

        policies.MapPost("/", async (UpsertAssignmentPoolDto dto, IRoundRobinAndRoutingService svc) =>
        {
            try { return Results.Ok(await svc.UpsertAssignmentPolicyAsync(dto)); }
            catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
        });

        policies.MapPut("/{id:long}", async (long id, UpsertAssignmentPoolDto dto, IRoundRobinAndRoutingService svc) =>
        {
            try { return Results.Ok(await svc.UpsertAssignmentPolicyAsync(dto, id)); }
            catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
        });

        policies.MapDelete("/{id:long}", async (long id, IRoundRobinAndRoutingService svc) =>
            await svc.DeleteAssignmentPolicyAsync(id) ? Results.Ok(new { ok = true }) : Results.NotFound());

        app.MapPost("/api/v1/assignments/round-robin/next", async (RoundRobinNextDto dto, IRoundRobinAndRoutingService svc) =>
        {
            try { return Results.Ok(await svc.PickNextAsync(dto)); }
            catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
        }).WithTags("Weighted Round-Robin Assignment Policies").RequireAuthorization();

        // ---- 3. Booking No-Show Auto-Recovery ----
        app.MapPost("/api/v1/bookings/{id}/mark-noshow", async (string id, MarkNoShowDto? dto, HttpContext http, IRoundRobinAndRoutingService svc) =>
        {
            try
            {
                var actor = ResolveActorName(http);
                var res = await svc.MarkNoShowAsync(id, dto, actor);
                return res is null ? Results.NotFound(new { id, error = "Không tìm thấy lịch hẹn để đánh dấu No-Show." }) : Results.Ok(res);
            }
            catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
        }).WithTags("No-Show Auto-Recovery").RequireAuthorization();

        app.MapGet("/api/v1/noshow-recoveries", async (string? status, int? page, int? pageSize, IRoundRobinAndRoutingService svc) =>
            Results.Ok(await svc.ListNoShowRecoveriesAsync(status, page ?? 1, pageSize ?? 25)))
            .WithTags("No-Show Auto-Recovery").RequireAuthorization();

        app.MapPost("/api/v1/noshow-recoveries/{token}/reschedule", async (string token, TokenRescheduleDto dto, HttpContext http, IRoundRobinAndRoutingService svc) =>
        {
            try
            {
                var actor = ResolveActorName(http);
                var res = await svc.RescheduleByTokenAsync(token, dto, actor);
                return res is null ? Results.NotFound(new { token, error = "Không tìm thấy Token phục hồi No-Show." }) : Results.Ok(res);
            }
            catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
        }).WithTags("No-Show Auto-Recovery").RequireAuthorization();

        // ---- 4. SLA Escalation & Booking Automation Rules ----
        var rules = app.MapGroup("/api/v1/automation-rules")
            .WithTags("SLA & Booking Automation Rules")
            .RequireAuthorization();

        rules.MapGet("/", async (string? ruleType, IRoundRobinAndRoutingService svc) =>
            Results.Ok(await svc.ListAutomationRulesAsync(ruleType)));

        rules.MapPost("/", async (UpsertAutomationRuleDto dto, IRoundRobinAndRoutingService svc) =>
        {
            try { return Results.Ok(await svc.UpsertAutomationRuleAsync(dto)); }
            catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
        });

        rules.MapPut("/{id:long}", async (long id, UpsertAutomationRuleDto dto, IRoundRobinAndRoutingService svc) =>
        {
            try { return Results.Ok(await svc.UpsertAutomationRuleAsync(dto, id)); }
            catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
        });

        rules.MapDelete("/{id:long}", async (long id, IRoundRobinAndRoutingService svc) =>
            await svc.DeleteAutomationRuleAsync(id) ? Results.Ok(new { ok = true }) : Results.NotFound());

        rules.MapPost("/{id:long}/dry-run", async (long id, IRoundRobinAndRoutingService svc) =>
        {
            var res = await svc.DryRunAutomationRuleAsync(id);
            return res is null ? Results.NotFound(new { id, error = "Không tìm thấy quy tắc tự động hóa." }) : Results.Ok(res);
        });

        var sla = app.MapGroup("/api/v1/sla-escalations")
            .WithTags("SLA & Booking Automation Rules")
            .RequireAuthorization();

        sla.MapGet("/", async (string? status, int? page, int? pageSize, IRoundRobinAndRoutingService svc) =>
            Results.Ok(await svc.ListSlaEscalationsAsync(status, page ?? 1, pageSize ?? 25)));

        sla.MapPost("/scan", async (IRoundRobinAndRoutingService svc, CancellationToken ct) =>
            Results.Ok(await svc.ScanAndEscalateSlaBreachesAsync(ct)));

        sla.MapPost("/{id:long}/acknowledge", async (long id, HttpContext http, IRoundRobinAndRoutingService svc) =>
        {
            var res = await svc.AcknowledgeSlaEscalationAsync(id, ResolveActorName(http));
            return res is null ? Results.NotFound(new { id, error = "Không tìm thấy cảnh báo SLA." }) : Results.Ok(res);
        });

        // ---- 5. SLA Policies Escalations & Escalation Rules ----
        var slaPolicies = app.MapGroup("/api/v1/sla-policies")
            .WithTags("SLA & Booking Automation Rules")
            .RequireAuthorization();

        slaPolicies.MapGet("/{id:long}/escalations", async (long id, IRoundRobinAndRoutingService svc, CancellationToken ct) =>
        {
            var res = await svc.GetSlaPolicyEscalationsAsync(id, ct);
            return res is null ? Results.NotFound(new { id, error = "Không tìm thấy chính sách SLA." }) : Results.Ok(res);
        });

        slaPolicies.MapPost("/{id:long}/escalations", async (long id, CreateSlaPolicyEscalationDto? dto, HttpContext http, IRoundRobinAndRoutingService svc, CancellationToken ct) =>
        {
            try
            {
                var res = await svc.CreateOrTriggerSlaPolicyEscalationAsync(id, dto, ResolveActorName(http), ct);
                return res is null ? Results.NotFound(new { id, error = "Không tìm thấy chính sách SLA." }) : Results.Ok(res);
            }
            catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
        });

        var escalationRules = app.MapGroup("/api/v1/escalation-rules")
            .WithTags("SLA & Booking Automation Rules")
            .RequireAuthorization();

        escalationRules.MapGet("/", async (string? ruleType, IRoundRobinAndRoutingService svc) =>
            Results.Ok(await svc.ListAutomationRulesAsync(ruleType)));

        escalationRules.MapPost("/", async (UpsertAutomationRuleDto dto, IRoundRobinAndRoutingService svc) =>
        {
            try { return Results.Ok(await svc.UpsertAutomationRuleAsync(dto)); }
            catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
        });

        escalationRules.MapPut("/{id:long}", async (long id, UpsertAutomationRuleDto dto, IRoundRobinAndRoutingService svc) =>
        {
            try { return Results.Ok(await svc.UpsertAutomationRuleAsync(dto, id)); }
            catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
        });

        escalationRules.MapDelete("/{id:long}", async (long id, IRoundRobinAndRoutingService svc) =>
            await svc.DeleteAutomationRuleAsync(id) ? Results.Ok(new { ok = true }) : Results.NotFound());

        escalationRules.MapPost("/{id:long}/dry-run", async (long id, IRoundRobinAndRoutingService svc) =>
        {
            var res = await svc.DryRunAutomationRuleAsync(id);
            return res is null ? Results.NotFound(new { id, error = "Không tìm thấy quy tắc leo thang SLA." }) : Results.Ok(res);
        });

        // ---- 6. Customer Duplicate Detection, Merge & Enrichment ----
        var customers = app.MapGroup("/api/v1/customers")
            .WithTags("Customer Deduplicate & Enrichment")
            .RequireAuthorization();

        customers.MapGet("/duplicates", async (IDeduplicateService svc, CancellationToken ct) =>
            Results.Ok(await svc.DetectDuplicates(ct)));

        customers.MapPost("/merge", async (MergeCustomersDto dto, HttpContext http, IDeduplicateService svc, CancellationToken ct) =>
        {
            try { return Results.Ok(await svc.MergeDuplicate(dto, ResolveActorName(http), ct)); }
            catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
        });

        customers.MapPost("/{id:long}/enrich", async (long id, EnrichCustomerDto? dto, HttpContext http, IDeduplicateService svc, CancellationToken ct) =>
        {
            var res = await svc.EnrichCustomer(id, dto, ResolveActorName(http), ct);
            return res is null ? Results.NotFound(new { id, error = "Không tìm thấy hồ sơ khách hàng." }) : Results.Ok(res);
        });

        customers.MapGet("/merge-audits", async (int? page, int? pageSize, IDeduplicateService svc, CancellationToken ct) =>
            Results.Ok(await svc.ListMergeAudits(page ?? 1, pageSize ?? 20, ct)));

        return app;
    }

    private static string ResolveActorName(HttpContext http) =>
        http.User.Identity?.Name
        ?? http.User.FindFirstValue("name")
        ?? http.User.FindFirstValue("email")
        ?? http.User.FindFirstValue("sub")
        ?? "Điều phối viên Xưởng";
}
