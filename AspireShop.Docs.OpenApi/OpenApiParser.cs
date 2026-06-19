using System.Text;
using System.Text.Json;

namespace AspireShop.Docs.OpenApi;

/// <summary>
/// Parses an OpenAPI 3.x JSON document into the small <see cref="OpenApiModel"/> used for
/// rendering. Hand-rolled over <see cref="JsonDocument"/> so the library carries no OpenAPI
/// dependency and is robust to the 3.0/3.1 differences that matter here (notably that
/// <c>type</c> can be a string or an array, and that nullable refs appear under <c>oneOf</c>).
/// </summary>
public static class OpenApiParser
{
    private static readonly string[] HttpMethods =
        ["get", "put", "post", "delete", "patch", "options", "head", "trace"];

    public static OpenApiModel Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var title = "API";
        var version = "";
        if (root.TryGetProperty("info", out var info))
        {
            title = info.TryGetProperty("title", out var t) ? t.GetString() ?? title : title;
            version = info.TryGetProperty("version", out var v) ? v.GetString() ?? version : version;
        }

        var operations = new List<ApiOperation>();
        if (root.TryGetProperty("paths", out var paths) && paths.ValueKind == JsonValueKind.Object)
        {
            foreach (var pathProp in paths.EnumerateObject())
            {
                var path = pathProp.Name;
                foreach (var methodProp in pathProp.Value.EnumerateObject())
                {
                    if (Array.IndexOf(HttpMethods, methodProp.Name.ToLowerInvariant()) < 0)
                    {
                        continue;
                    }

                    operations.Add(ParseOperation(methodProp.Name, path, methodProp.Value));
                }
            }
        }

        var schemas = new Dictionary<string, ApiSchema>(StringComparer.Ordinal);
        if (root.TryGetProperty("components", out var components)
            && components.TryGetProperty("schemas", out var schemaObj)
            && schemaObj.ValueKind == JsonValueKind.Object)
        {
            foreach (var schemaProp in schemaObj.EnumerateObject())
            {
                schemas[schemaProp.Name] = ParseSchema(schemaProp.Name, schemaProp.Value);
            }
        }

        return new OpenApiModel(title, version, operations, schemas);
    }

    private static ApiOperation ParseOperation(string method, string path, JsonElement op)
    {
        string? tag = null;
        if (op.TryGetProperty("tags", out var tags) && tags.ValueKind == JsonValueKind.Array)
        {
            foreach (var tagEl in tags.EnumerateArray())
            {
                tag = tagEl.GetString();
                break;
            }
        }

        var summary = op.TryGetProperty("summary", out var s) ? s.GetString() : null;
        var description = op.TryGetProperty("description", out var d) ? d.GetString() : null;

        var parameters = new List<ApiParameter>();
        if (op.TryGetProperty("parameters", out var paramArr) && paramArr.ValueKind == JsonValueKind.Array)
        {
            foreach (var p in paramArr.EnumerateArray())
            {
                var name = p.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
                var inWhere = p.TryGetProperty("in", out var i) ? i.GetString() ?? "" : "";
                var required = p.TryGetProperty("required", out var r) && r.ValueKind == JsonValueKind.True;
                var schema = p.TryGetProperty("schema", out var sc) ? sc : default;
                var type = schema.ValueKind == JsonValueKind.Object ? Describe(schema) : "";
                string? def = null;
                if (schema.ValueKind == JsonValueKind.Object && schema.TryGetProperty("default", out var dv))
                {
                    def = dv.ToString();
                }

                parameters.Add(new ApiParameter(name, inWhere, required, type, def));
            }
        }

        var responses = new List<ApiResponse>();
        if (op.TryGetProperty("responses", out var respObj) && respObj.ValueKind == JsonValueKind.Object)
        {
            foreach (var resp in respObj.EnumerateObject())
            {
                var rdesc = resp.Value.TryGetProperty("description", out var rd) ? rd.GetString() ?? "" : "";
                string? contentType = null;
                string? schemaName = null;
                if (resp.Value.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.Object)
                {
                    foreach (var media in content.EnumerateObject())
                    {
                        contentType = media.Name;
                        if (media.Value.TryGetProperty("schema", out var rs))
                        {
                            schemaName = RefName(rs);
                        }
                        break;
                    }
                }

                responses.Add(new ApiResponse(resp.Name, rdesc, contentType, schemaName));
            }
        }

        // Sort responses numerically so 200 leads 400/404.
        responses.Sort((a, b) => string.CompareOrdinal(a.StatusCode, b.StatusCode));

        return new ApiOperation(
            method.ToUpperInvariant(), path, Slug(method, path), tag, summary, description, parameters, responses);
    }

    private static ApiSchema ParseSchema(string name, JsonElement schema)
    {
        var required = new HashSet<string>(StringComparer.Ordinal);
        if (schema.TryGetProperty("required", out var req) && req.ValueKind == JsonValueKind.Array)
        {
            foreach (var r in req.EnumerateArray())
            {
                if (r.GetString() is { } rn)
                {
                    required.Add(rn);
                }
            }
        }

        var properties = new List<ApiProperty>();
        if (schema.TryGetProperty("properties", out var props) && props.ValueKind == JsonValueKind.Object)
        {
            foreach (var prop in props.EnumerateObject())
            {
                properties.Add(new ApiProperty(prop.Name, Describe(prop.Value), required.Contains(prop.Name)));
            }
        }

        return new ApiSchema(name, properties);
    }

    /// <summary>The referenced component schema name, if the schema is (or wraps) a <c>$ref</c>.</summary>
    private static string? RefName(JsonElement schema)
    {
        if (schema.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        if (schema.TryGetProperty("$ref", out var refEl) && refEl.GetString() is { } r)
        {
            return r[(r.LastIndexOf('/') + 1)..];
        }

        if (schema.TryGetProperty("items", out var items))
        {
            return RefName(items);
        }

        return null;
    }

    /// <summary>A short human-readable type display for a schema element.</summary>
    private static string Describe(JsonElement schema)
    {
        if (schema.ValueKind != JsonValueKind.Object)
        {
            return "";
        }

        if (schema.TryGetProperty("$ref", out var refEl) && refEl.GetString() is { } r)
        {
            return r[(r.LastIndexOf('/') + 1)..];
        }

        if (schema.TryGetProperty("oneOf", out var oneOf) && oneOf.ValueKind == JsonValueKind.Array)
        {
            var parts = new List<string>();
            var nullable = false;
            foreach (var sub in oneOf.EnumerateArray())
            {
                var desc = Describe(sub);
                if (desc is "null" or "")
                {
                    nullable = true;
                }
                else
                {
                    parts.Add(desc);
                }
            }

            var joined = parts.Count > 0 ? string.Join(" or ", parts) : "object";
            return nullable ? joined + "?" : joined;
        }

        if (schema.TryGetProperty("type", out var typeEl))
        {
            if (typeEl.ValueKind == JsonValueKind.Array)
            {
                var types = new List<string>();
                var nullable = false;
                foreach (var t in typeEl.EnumerateArray())
                {
                    var ts = t.GetString();
                    if (ts == "null")
                    {
                        nullable = true;
                    }
                    else if (ts is not null)
                    {
                        types.Add(ts);
                    }
                }

                // ASP.NET emits ["integer","string"] for int-as-string tolerant binding — show the primary.
                var primary = types.Count > 0 ? types[0] : "object";
                return nullable ? primary + "?" : primary;
            }

            var single = typeEl.GetString() ?? "object";
            if (single == "array")
            {
                var itemType = schema.TryGetProperty("items", out var items) ? Describe(items) : "object";
                return $"array of {itemType}";
            }

            if (schema.TryGetProperty("format", out var fmt) && fmt.GetString() is { } f)
            {
                return $"{single} ({f})";
            }

            return single;
        }

        return "object";
    }

    private static string Slug(string method, string path)
    {
        var sb = new StringBuilder(method.ToLowerInvariant());
        foreach (var ch in path)
        {
            if (char.IsLetterOrDigit(ch))
            {
                sb.Append(char.ToLowerInvariant(ch));
            }
            else if (ch is '/' or '-' or '_' or '{' or '}')
            {
                if (sb.Length > 0 && sb[^1] != '-')
                {
                    sb.Append('-');
                }
            }
        }

        return sb.ToString().Trim('-');
    }
}
