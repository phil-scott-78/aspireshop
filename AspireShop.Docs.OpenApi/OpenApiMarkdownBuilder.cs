using System.Text;

namespace AspireShop.Docs.OpenApi;

/// <summary>
/// Builds the Markdown body for each API-reference page from an <see cref="OpenApiModel"/>. The
/// strings are rendered to HTML at request time by the page components — nothing is written to
/// disk. Tables, links, and headings flow through the same Markdig pipeline the rest of the docs
/// use, so search, the on-page outline, and xref behave exactly as they do for authored pages.
/// </summary>
public static class OpenApiMarkdownBuilder
{
    /// <summary>The index body: a one-row-per-operation table linking to each operation page.</summary>
    public static string IndexBody(OpenApiModel model, OpenApiDocsOptions options)
    {
        var sb = new StringBuilder();

        sb.Append("> [!NOTE]\n");
        sb.Append("> This section is generated from the service's OpenAPI document at request time, so it stays in step with the code.\n\n");

        sb.Append($"**{model.Title}** exposes the following operations.\n\n");

        sb.Append("| Operation | Responses |\n| --- | --- |\n");
        foreach (var op in model.Operations)
        {
            var statuses = string.Join(", ", op.Responses.Select(r => $"`{r.StatusCode}`"));
            sb.Append($"| [`{op.Method} {op.Path}`]({options.BaseUrlPath}/{op.Slug}) | {statuses} |\n");
        }

        if (model.Schemas.Count > 0)
        {
            sb.Append($"\nSee the [data models]({options.BaseUrlPath}/models) for the shapes these operations return.\n");
        }

        return sb.ToString();
    }

    /// <summary>One operation's body: signature, parameters, responses, referenced schemas, example.</summary>
    public static string OperationBody(OpenApiModel model, ApiOperation op, OpenApiDocsOptions options)
    {
        var sb = new StringBuilder();

        sb.Append($"`{op.Method}` `{op.Path}`\n\n");

        if (!string.IsNullOrWhiteSpace(op.Description))
        {
            sb.Append(op.Description).Append("\n\n");
        }

        sb.Append("## Parameters\n\n");
        if (op.Parameters.Count == 0)
        {
            sb.Append("_None._\n\n");
        }
        else
        {
            sb.Append("| Name | In | Type | Required | Default |\n| --- | --- | --- | --- | --- |\n");
            foreach (var p in op.Parameters)
            {
                sb.Append($"| `{p.Name}` | {p.In} | {p.Type} | {(p.Required ? "yes" : "no")} | {(p.Default is null ? "—" : $"`{p.Default}`")} |\n");
            }

            sb.Append('\n');
        }

        sb.Append("## Responses\n\n");
        sb.Append("| Status | Description | Body |\n| --- | --- | --- |\n");
        foreach (var r in op.Responses)
        {
            var body = r.SchemaName is { } sn
                ? $"[`{sn}`]({options.BaseUrlPath}/models)"
                : (r.ContentType ?? "—");
            sb.Append($"| `{r.StatusCode}` | {r.Description} | {body} |\n");
        }

        sb.Append('\n');

        // Inline the directly-referenced response schemas so the page is self-contained.
        var referenced = op.Responses
            .Select(r => r.SchemaName)
            .Where(n => n is not null && model.Schemas.ContainsKey(n))
            .Distinct()
            .ToList();

        foreach (var name in referenced)
        {
            var schema = model.Schemas[name!];
            sb.Append($"### Response body: `{schema.Name}`\n\n");
            AppendSchemaTable(sb, schema);
        }

        if (op.Method == "GET")
        {
            sb.Append("## Example\n\n");
            sb.Append("```bash\n");
            sb.Append($"curl \"$CATALOG{op.Path}\"\n");
            sb.Append("```\n");
        }

        return sb.ToString();
    }

    /// <summary>The data-models body: a property table per component schema.</summary>
    public static string ModelsBody(OpenApiModel model)
    {
        var sb = new StringBuilder();

        foreach (var schema in model.Schemas.Values.OrderBy(s => s.Name, StringComparer.Ordinal))
        {
            sb.Append($"## {schema.Name}\n\n");
            AppendSchemaTable(sb, schema);
        }

        return sb.ToString();
    }

    private static void AppendSchemaTable(StringBuilder sb, ApiSchema schema)
    {
        if (schema.Properties.Count == 0)
        {
            sb.Append("_No properties._\n\n");
            return;
        }

        sb.Append("| Property | Type | Required |\n| --- | --- | --- |\n");
        foreach (var p in schema.Properties)
        {
            sb.Append($"| `{p.Name}` | {p.Type} | {(p.Required ? "yes" : "no")} |\n");
        }

        sb.Append('\n');
    }
}
