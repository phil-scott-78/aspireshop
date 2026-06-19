namespace AspireShop.Docs.OpenApi;

/// <summary>A flattened view of an OpenAPI document — just enough to render reference docs.</summary>
public sealed record OpenApiModel(
    string Title,
    string Version,
    IReadOnlyList<ApiOperation> Operations,
    IReadOnlyDictionary<string, ApiSchema> Schemas);

/// <summary>One HTTP operation (a method on a path).</summary>
public sealed record ApiOperation(
    string Method,
    string Path,
    string Slug,
    string? Tag,
    string? Summary,
    string? Description,
    IReadOnlyList<ApiParameter> Parameters,
    IReadOnlyList<ApiResponse> Responses);

/// <summary>A request parameter (query, path, or header).</summary>
public sealed record ApiParameter(
    string Name,
    string In,
    bool Required,
    string Type,
    string? Default);

/// <summary>One response entry keyed by status code.</summary>
public sealed record ApiResponse(
    string StatusCode,
    string Description,
    string? ContentType,
    string? SchemaName);

/// <summary>A component schema (object model).</summary>
public sealed record ApiSchema(
    string Name,
    IReadOnlyList<ApiProperty> Properties);

/// <summary>A property on a component schema.</summary>
public sealed record ApiProperty(
    string Name,
    string Type,
    bool Required);
