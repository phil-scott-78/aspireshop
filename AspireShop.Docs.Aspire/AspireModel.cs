namespace AspireShop.Docs.Aspire;

/// <summary>A flattened view of an Aspire manifest — the resources and how they connect.</summary>
public sealed record AspireModel(IReadOnlyList<AspireResource> Resources)
{
    private readonly HashSet<string> _shownNames =
        Resources.Where(r => r.IsShown).Select(r => r.Name).ToHashSet(StringComparer.Ordinal);

    private readonly HashSet<string> _secretNames =
        Resources.Where(r => r.IsSecret).Select(r => r.Name).ToHashSet(StringComparer.Ordinal);

    /// <summary>The resources worth showing in docs (containers, projects, databases) — not the
    /// generated parameters/secrets/conditionals that are wiring noise.</summary>
    public IReadOnlyList<AspireResource> Shown { get; } =
        Resources.Where(r => r.IsShown).ToList();

    /// <summary>True when <paramref name="name"/> is one of the shown resources (so it's safe to link).</summary>
    public bool IsShownName(string name) => _shownNames.Contains(name);

    /// <summary>True when <paramref name="name"/> is a secret parameter — used to flag config values
    /// (like passwords) that resolve from a generated secret rather than show their contents.</summary>
    public bool IsSecretName(string name) => _secretNames.Contains(name);

    /// <summary>References from <paramref name="resource"/> that point at another shown resource.</summary>
    public IEnumerable<string> ShownReferences(AspireResource resource)
        => resource.References.Where(r => _shownNames.Contains(r) && r != resource.Name);
}

/// <summary>One resource in the graph.</summary>
public sealed record AspireResource(
    string Name,
    string Type,
    string? Image,
    string? Project,
    string? ConnectionString,
    IReadOnlyList<AspireBinding> Bindings,
    IReadOnlyList<AspireEnvVar> Env,
    IReadOnlyList<string> References,
    bool IsSecret)
{
    /// <summary>True for containers, projects, and value resources that carry a connection string
    /// (e.g. a database) — the resources a reader cares about. Parameters, secrets, encoded/derived
    /// values, and empty conditionals are excluded.</summary>
    public bool IsShown =>
        Type is "container.v0" or "project.v0"
        || (Type == "value.v0" && !string.IsNullOrEmpty(ConnectionString));

    /// <summary>True when any binding is marked external (reachable from outside the app network).</summary>
    public bool IsExternal => Bindings.Any(b => b.External);

    /// <summary>The environment-variable keys the AppHost injects (the keys of <see cref="Env"/>).</summary>
    public IReadOnlyList<string> EnvKeys => Env.Select(e => e.Key).ToList();

    /// <summary>A friendly one-word kind for display.</summary>
    public string Kind => Type switch
    {
        "container.v0" => "Container",
        "project.v0" => "Project",
        "value.v0" => "Database",
        "parameter.v0" => "Parameter",
        _ => Type,
    };
}

/// <summary>One environment variable the AppHost injects into a resource: the key and its value
/// template (which may contain <c>{resource.…}</c> placeholders resolved at deploy/run time).</summary>
public sealed record AspireEnvVar(string Key, string Value);

/// <summary>A network endpoint exposed by a resource.</summary>
public sealed record AspireBinding(
    string Name,
    string Scheme,
    string? Transport,
    int? TargetPort,
    bool External);
