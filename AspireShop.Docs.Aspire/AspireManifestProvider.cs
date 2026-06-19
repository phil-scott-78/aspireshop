using Microsoft.Extensions.Hosting;
using Pennington.Infrastructure;

namespace AspireShop.Docs.Aspire;

/// <summary>
/// Reads the Aspire manifest (the app model) once and caches the parsed <see cref="AspireModel"/>
/// in an <see cref="AsyncLazy{T}"/>. Shared by the content services that surface it — the
/// architecture/topology section and the configuration/environment section — so the manifest is
/// read and parsed a single time and both sections render from the same cached model. A
/// <c>null</c> model means no manifest was found, and those sections silently disappear.
/// </summary>
public sealed class AspireManifestProvider
{
    private readonly AsyncLazy<AspireModel?> _modelLazy;

    /// <summary>Creates the provider; the manifest read runs once on first access and is then cached.</summary>
    public AspireManifestProvider(IHostEnvironment env)
    {
        _modelLazy = new AsyncLazy<AspireModel?>(() => LoadAsync(env));
    }

    /// <summary>The parsed Aspire model, or <c>null</c> when no manifest was found. Awaits the one shared read.</summary>
    public Task<AspireModel?> GetModelAsync() => _modelLazy.Task;

    private static async Task<AspireModel?> LoadAsync(IHostEnvironment env)
    {
        var manifestPath = Path.Combine(env.ContentRootPath, "aspire-manifest.json");
        if (!File.Exists(manifestPath))
        {
            return null;
        }

        var json = await File.ReadAllTextAsync(manifestPath);
        return AspireManifestParser.Parse(json);
    }
}
