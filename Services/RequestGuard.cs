using System.Collections.Concurrent;
using System.Reflection;

namespace MiniBooking.Services;

/// <summary>Chặn dữ liệu thiếu hoặc sai khoảng ở một chỗ trước khi vào nghiệp vụ, để trả 400 thay vì lỗi 500.</summary>
public static class RequestGuard
{
    private sealed record Rule(PropertyInfo Prop, bool Required, bool RejectBlank);
    private static readonly ConcurrentDictionary<Type, Rule[]> Rules = new();
    private static readonly string[] IdentityFields = ["Code", "Name", "FullName", "CustomerName", "Phone"];

    public static async ValueTask<object?> FilterAsync(EndpointFilterInvocationContext ctx, EndpointFilterDelegate next)
    {
        // PUT .../{code} lấy mã từ đường dẫn, thân không cần gửi lại mã.
        var codeFromRoute = HttpMethods.IsPut(ctx.HttpContext.Request.Method) && ctx.HttpContext.Request.RouteValues.ContainsKey("code");
        foreach (var arg in ctx.Arguments)
        {
            if (arg is null || arg.GetType().Namespace is not { } ns || !ns.StartsWith("MiniBooking", StringComparison.Ordinal) || !arg.GetType().Name.EndsWith("Dto", StringComparison.Ordinal)) continue;
            if (Check(arg, codeFromRoute) is { } error) return Results.BadRequest(new { error });
        }
        return await next(ctx);
    }

    public static string? Check(object dto, bool codeFromRoute = false)
    {
        var rules = Rules.GetOrAdd(dto.GetType(), Build);
        for (var i = 0; i < rules.Length; i++)
        {
            var (prop, required, rejectBlank) = rules[i];
            if (i == 0 && codeFromRoute) continue;
            var value = prop.GetValue(dto);
            if (required && (value is null || (rejectBlank && string.IsNullOrWhiteSpace(value as string)))) return $"Thiếu {prop.Name}.";
            if (value is DateTime d && (d.Year is < 2000 or > 2100)) return $"{prop.Name} không hợp lệ.";
            if (value is decimal and < 0 or int and < 0) return $"{prop.Name} không được âm.";
        }
        return null;
    }

    private static Rule[] Build(Type t)
    {
        var nullability = new NullabilityInfoContext();
        var ctor = t.GetConstructors().OrderByDescending(c => c.GetParameters().Length).First();
        return ctor.GetParameters().Select((p, i) => (p, i, prop: t.GetProperty(p.Name!))).Where(x => x.prop is not null)
            .Select(x => new Rule(x.prop!,
                x.p.ParameterType == typeof(string) && nullability.Create(x.p).WriteState != NullabilityState.Nullable,
                (x.i == 0 && !x.p.HasDefaultValue) || IdentityFields.Contains(x.p.Name)))
            .ToArray();
    }
}
