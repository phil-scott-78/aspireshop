using System.Text.Json;
using System.Text.RegularExpressions;

namespace AspireShop.Docs.Aspire;

/// <summary>
/// Parses an Aspire manifest (<c>aspire-manifest.json</c>) into an <see cref="AspireModel"/>.
/// Reference edges are recovered from the manifest's own placeholder syntax: a value like
/// <c>{catalogdb.connectionString}</c> or <c>{postgres.bindings.tcp.host}</c> means "this resource
/// depends on <c>catalogdb</c> / <c>postgres</c>".
/// </summary>
public static partial class AspireManifestParser
{
    [GeneratedRegex(@"\{([^.}]+)\.[^}]*\}")]
    private static partial Regex PlaceholderRegex();

    public static AspireModel Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var resources = new List<AspireResource>();
        if (!root.TryGetProperty("resources", out var resObj) || resObj.ValueKind != JsonValueKind.Object)
        {
            return new AspireModel(resources);
        }

        foreach (var res in resObj.EnumerateObject())
        {
            var name = res.Name;
            var value = res.Value;

            var type = value.TryGetProperty("type", out var t) ? t.GetString() ?? "" : "";
            var image = value.TryGetProperty("image", out var im) ? im.GetString() : null;
            var project = value.TryGetProperty("path", out var p) ? p.GetString() : null;
            var connectionString = value.TryGetProperty("connectionString", out var cs) ? cs.GetString() : null;

            var bindings = new List<AspireBinding>();
            if (value.TryGetProperty("bindings", out var bObj) && bObj.ValueKind == JsonValueKind.Object)
            {
                foreach (var b in bObj.EnumerateObject())
                {
                    var bv = b.Value;
                    bindings.Add(new AspireBinding(
                        b.Name,
                        bv.TryGetProperty("scheme", out var sch) ? sch.GetString() ?? "" : "",
                        bv.TryGetProperty("transport", out var tr) ? tr.GetString() : null,
                        bv.TryGetProperty("targetPort", out var tp) && tp.TryGetInt32(out var port) ? port : null,
                        bv.TryGetProperty("external", out var ext) && ext.ValueKind == JsonValueKind.True));
                }
            }

            var env = new List<AspireEnvVar>();
            var references = new HashSet<string>(StringComparer.Ordinal);

            void ScanRefs(string? s)
            {
                if (string.IsNullOrEmpty(s))
                {
                    return;
                }

                foreach (Match m in PlaceholderRegex().Matches(s))
                {
                    var target = m.Groups[1].Value;
                    if (target != name)
                    {
                        references.Add(target);
                    }
                }
            }

            ScanRefs(connectionString);

            if (value.TryGetProperty("env", out var envObj) && envObj.ValueKind == JsonValueKind.Object)
            {
                foreach (var e in envObj.EnumerateObject())
                {
                    var envValue = e.Value.ValueKind == JsonValueKind.String
                        ? e.Value.GetString() ?? ""
                        : e.Value.GetRawText();
                    ScanRefs(envValue);
                    env.Add(new AspireEnvVar(e.Name, envValue));
                }
            }

            // A parameter is secret when its generated/declared input is marked secret — used to flag
            // config values that resolve from it (e.g. {postgres-password.value}) rather than leak them.
            var isSecret = type == "parameter.v0"
                && value.TryGetProperty("inputs", out var inputs)
                && inputs.TryGetProperty("value", out var inputValue)
                && inputValue.TryGetProperty("secret", out var secret)
                && secret.ValueKind == JsonValueKind.True;

            resources.Add(new AspireResource(
                name, type, image, project, connectionString, bindings, env, references.ToList(), isSecret));
        }

        return new AspireModel(resources);
    }
}
