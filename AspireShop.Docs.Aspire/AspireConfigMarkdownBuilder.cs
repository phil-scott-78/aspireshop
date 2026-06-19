using System.Text;

namespace AspireShop.Docs.Aspire;

/// <summary>
/// Builds the Markdown body for each configuration page from an <see cref="AspireModel"/>. The
/// strings are rendered to HTML at request time by the page component — nothing is written to disk.
/// Each resource's injected settings are grouped into readable categories; values keep their
/// manifest <c>{resource.…}</c> placeholders verbatim, with the referenced resources linked to the
/// architecture section and values that resolve from a secret parameter flagged rather than shown.
/// </summary>
public static class AspireConfigMarkdownBuilder
{
    /// <summary>The index body: a note plus a per-resource summary of injected configuration.</summary>
    public static string IndexBody(AspireModel model, AspireConfigurationDocsOptions options)
    {
        var sb = new StringBuilder();

        sb.Append("> [!NOTE]\n");
        sb.Append("> This page is generated from the Aspire manifest at request time, so it mirrors the configuration the AppHost actually injects into each resource.\n\n");

        sb.Append("| Resource | Kind | Settings | Categories |\n| --- | --- | --- | --- |\n");
        foreach (var res in model.Shown)
        {
            var count = res.Env.Count + (string.IsNullOrEmpty(res.ConnectionString) ? 0 : 1);
            var categories = CategoriesFor(res);
            var cats = categories.Count == 0 ? "—" : string.Join(", ", categories);
            sb.Append($"| [`{res.Name}`]({options.BaseUrlPath}/{res.Name}) | {res.Kind} | {count} | {cats} |\n");
        }

        sb.Append('\n');
        sb.Append("Categories: **Connection strings** (`ConnectionStrings__*`), **Service discovery** (`services__*`), ");
        sb.Append("**Endpoints & hosting** (ports, forwarded headers), **OpenTelemetry** (`OTEL_*`), and **Integration & app settings**. ");
        sb.Append("A 🔒 marks a value that resolves from a generated secret (such as a password) rather than showing its contents.\n");

        return sb.ToString();
    }

    /// <summary>One resource's body: its connection string (if any) and its injected environment, grouped by category.</summary>
    public static string ResourceBody(AspireModel model, AspireResource res, AspireConfigurationDocsOptions options)
    {
        var sb = new StringBuilder();

        sb.Append($"**Kind:** {res.Kind}");
        if (res.IsExternal)
        {
            sb.Append(" · externally reachable");
        }

        sb.Append("\n\n");

        if (!string.IsNullOrEmpty(res.ConnectionString))
        {
            sb.Append("## Connection string\n\n");
            sb.Append($"The connection string other resources use to reach `{res.Name}`:\n\n");
            sb.Append("| Value |\n| --- |\n");
            sb.Append($"| {ValueCell(model, res.ConnectionString!, res.Name, options)} |\n\n");
        }

        if (res.Env.Count == 0)
        {
            if (string.IsNullOrEmpty(res.ConnectionString))
            {
                sb.Append("_No configuration is injected into this resource._\n");
            }

            return sb.ToString();
        }

        sb.Append("## Environment variables\n\n");
        sb.Append($"Injected by the AppHost when `{res.Name}` starts.\n\n");

        var grouped = res.Env
            .GroupBy(e => Categorize(e.Key))
            .OrderBy(g => g.Key.Order);

        foreach (var group in grouped)
        {
            sb.Append($"### {group.Key.Label}\n\n");
            sb.Append("| Setting | Value |\n| --- | --- |\n");
            foreach (var env in group)
            {
                sb.Append($"| `{Escape(env.Key)}` | {ValueCell(model, env.Value, res.Name, options)} |\n");
            }

            sb.Append('\n');
        }

        return sb.ToString();
    }

    /// <summary>Renders a value as inline code, flags it when it resolves from a secret, and links any
    /// shown resources it references to the architecture section.</summary>
    private static string ValueCell(AspireModel model, string value, string selfName, AspireConfigurationDocsOptions options)
    {
        var (shownRefs, hasSecret) = AnalyzeRefs(model, value, selfName);

        var sb = new StringBuilder();
        sb.Append('`').Append(Escape(value)).Append('`');

        if (hasSecret)
        {
            sb.Append(" 🔒 _secret_");
        }

        if (shownRefs.Count > 0)
        {
            sb.Append(" → ");
            sb.Append(string.Join(", ", shownRefs.Select(r => $"[`{r}`]({options.ArchitectureBaseUrlPath}/{r})")));
        }

        return sb.ToString();
    }

    /// <summary>Finds which shown resources a value references (for linking) and whether it resolves
    /// from a secret parameter (for flagging), by matching <c>{name.…}</c>/<c>{name}</c> placeholders.</summary>
    private static (IReadOnlyList<string> ShownRefs, bool HasSecret) AnalyzeRefs(AspireModel model, string value, string selfName)
    {
        var shown = new List<string>();
        var hasSecret = false;

        foreach (var res in model.Resources)
        {
            if (res.Name == selfName)
            {
                continue;
            }

            if (!value.Contains("{" + res.Name + ".", StringComparison.Ordinal)
                && !value.Contains("{" + res.Name + "}", StringComparison.Ordinal))
            {
                continue;
            }

            if (model.IsShownName(res.Name) && !shown.Contains(res.Name))
            {
                shown.Add(res.Name);
            }

            if (model.IsSecretName(res.Name))
            {
                hasSecret = true;
            }
        }

        return (shown, hasSecret);
    }

    private static readonly (int Order, string Label) ConnectionStrings = (1, "Connection strings");
    private static readonly (int Order, string Label) ServiceDiscovery = (2, "Service discovery");
    private static readonly (int Order, string Label) Endpoints = (3, "Endpoints & hosting");
    private static readonly (int Order, string Label) Telemetry = (4, "OpenTelemetry");
    private static readonly (int Order, string Label) AppSettings = (5, "Integration & app settings");

    private static (int Order, string Label) Categorize(string key)
    {
        if (key.StartsWith("ConnectionStrings__", StringComparison.Ordinal))
        {
            return ConnectionStrings;
        }

        if (key.StartsWith("services__", StringComparison.Ordinal))
        {
            return ServiceDiscovery;
        }

        if (key.StartsWith("OTEL_", StringComparison.Ordinal))
        {
            return Telemetry;
        }

        if (key.StartsWith("ASPNETCORE_", StringComparison.Ordinal)
            || key.EndsWith("_PORTS", StringComparison.Ordinal)
            || key.Contains("PORT", StringComparison.Ordinal))
        {
            return Endpoints;
        }

        return AppSettings;
    }

    /// <summary>The distinct categories present for a resource, in display order, including the
    /// resource's own connection string.</summary>
    private static IReadOnlyList<string> CategoriesFor(AspireResource res)
    {
        var present = new SortedSet<(int Order, string Label)>();

        if (!string.IsNullOrEmpty(res.ConnectionString))
        {
            present.Add(ConnectionStrings);
        }

        foreach (var env in res.Env)
        {
            present.Add(Categorize(env.Key));
        }

        return present.Select(p => p.Label).ToList();
    }

    /// <summary>Escapes the pipe so a value can't break out of a Markdown table cell.</summary>
    private static string Escape(string value) => value.Replace("|", "\\|");
}
