using System.Globalization;
using System.Text.Json;
using IntranetMcp.Core;
using IntranetMcp.Core.Browsing;
using IntranetMcp.Core.SharePoint;

namespace IntranetMcp.Browser;

/// <summary>SharePoint REST calls (sharepoint-write spec): fixed requests from the site's own origin, with the signed-in session.</summary>
public sealed partial class PlaywrightBrowser
{
    private const int FileExistsCode = -2130575257;

    // One fixed script; only the operation and its data are passed in. Never a client-supplied script or request.
    private const string RestScript = """
        async ({ op, folder, name, content, overwrite }) => {
          const q = s => encodeURIComponent("'" + s.replace(/'/g, "''") + "'");
          const json = { 'Accept': 'application/json;odata=nometadata' };
          const call = async (path, method, headers, body) => {
            const r = await fetch(location.origin + path, { method, headers, body, credentials: 'include' });
            const text = await r.text();
            return { status: r.status, text };
          };
          const site = new URL(location.href).pathname.replace(/\/_api\/.*$/, '');
          const api = site + '/_api/web';
          const digestOf = async () => {
            const d = await call(site + '/_api/contextinfo', 'POST', json, '');
            if (d.status !== 200) return { fail: d };
            return { value: JSON.parse(d.text).FormDigestValue };
          };
          if (op === 'list') {
            const sel = '?$select=Name,ServerRelativeUrl,UniqueId,Length,TimeLastModified';
            const files = await call(api + '/GetFolderByServerRelativePath(decodedurl=' + q(folder) + ')/Files' + sel, 'GET', json);
            if (files.status !== 200) return files;
            const folders = await call(api + '/GetFolderByServerRelativePath(decodedurl=' + q(folder) + ')/Folders' + sel.replace(',Length', ''), 'GET', json);
            if (folders.status !== 200) return folders;
            return { status: 200, text: JSON.stringify({ files: JSON.parse(files.text).value, folders: JSON.parse(folders.text).value }) };
          }
          const d = await digestOf();
          if (d.fail) return d.fail;
          const headers = { ...json, 'X-RequestDigest': d.value };
          if (op === 'recycle') {
            return await call(api + '/GetFileByServerRelativePath(decodedurl=' + q(folder + '/' + name) + ')/recycle()', 'POST', headers, '');
          }
          return await call(api + '/GetFolderByServerRelativePath(decodedurl=' + q(folder) + ')/Files/add(url=' + q(name) + ',overwrite=' + (overwrite ? 'true' : 'false') + ')',
            'POST', { ...headers, 'Content-Type': 'text/plain;charset=utf-8' }, content);
        }
        """;

    public async Task<IReadOnlyList<SharePointItem>> ListSharePointFolderAsync(
        Uri siteUrl, string folderPath, INavigationGuard guard, CancellationToken cancellationToken)
    {
        var result = await RestAsync(siteUrl, new RestRequest("list", folderPath, null, null, false), guard, cancellationToken).ConfigureAwait(false);
        using var doc = JsonDocument.Parse(result.Text);
        var items = new List<SharePointItem>();
        foreach (var f in doc.RootElement.GetProperty("folders").EnumerateArray())
        {
            items.Add(ToItem(f, true));
        }

        foreach (var f in doc.RootElement.GetProperty("files").EnumerateArray())
        {
            items.Add(ToItem(f, false));
        }

        return items;
    }

    public async Task<string> RecycleSharePointFileAsync(Uri siteUrl, string filePath, INavigationGuard guard, CancellationToken cancellationToken)
    {
        var slash = filePath.LastIndexOf('/');
        var result = await RestAsync(siteUrl, new RestRequest("recycle", filePath[..slash], filePath[(slash + 1)..], null, false), guard, cancellationToken)
            .ConfigureAwait(false);
        using var doc = JsonDocument.Parse(result.Text);
        return doc.RootElement.TryGetProperty("value", out var v) ? v.GetString() ?? string.Empty : string.Empty;
    }

    public async Task<SharePointItem> UploadSharePointTextAsync(
        Uri siteUrl, string folderPath, string name, string content, bool overwrite, INavigationGuard guard, CancellationToken cancellationToken)
    {
        var result = await RestAsync(siteUrl, new RestRequest("upload", folderPath, name, content, overwrite), guard, cancellationToken, name).ConfigureAwait(false);
        using var doc = JsonDocument.Parse(result.Text);
        return ToItem(doc.RootElement, false);
    }

    private static SharePointItem ToItem(JsonElement e, bool folder) =>
        new(e.GetProperty("Name").GetString() ?? string.Empty,
            e.GetProperty("ServerRelativeUrl").GetString() ?? string.Empty,
            e.TryGetProperty("UniqueId", out var id) ? id.GetString() ?? string.Empty : string.Empty,
            !folder && e.TryGetProperty("Length", out var len) ? long.Parse(len.GetString() ?? "0", CultureInfo.InvariantCulture) : 0,
            e.TryGetProperty("TimeLastModified", out var t) && t.TryGetDateTimeOffset(out var m) ? m : null,
            folder);

    private async Task<RestResult> RestAsync(Uri siteUrl, RestRequest request, INavigationGuard guard, CancellationToken cancellationToken, string? existsName = null)
    {
        // A page of the site gives the script its origin and the session cookies; the request itself is fixed.
        var bootstrap = new Uri(siteUrl.AbsoluteUri.TrimEnd('/') + "/_api/web?$select=Id");
        return await RunAsync(bootstrap, guard, 0, async call =>
        {
            var raw = await call.Page.EvaluateAsync<JsonElement>(RestScript, new
            {
                op = request.Op,
                folder = request.Folder,
                name = request.Name,
                content = request.Content,
                overwrite = request.Overwrite,
            }).ConfigureAwait(false);
            var status = raw.GetProperty("status").GetInt32();
            var text = raw.GetProperty("text").GetString() ?? string.Empty;
            if (status is >= 200 and < 300)
            {
                return new RestResult(text);
            }

            throw RestError(status, text, existsName);
        }, cancellationToken).ConfigureAwait(false);
    }

    private static IntranetMcpException RestError(int status, string text, string? existsName)
    {
        if (existsName is not null && status == 400 && ErrorCode(text) == FileExistsCode)
        {
            return BrowserErrors.FileExists(existsName);
        }

        return status switch
        {
            401 or 403 => new IntranetMcpException(ErrorCodes.Blocked, "SharePoint refused the request (no permission or not signed in)."),
            404 => IntranetMcpException.InvalidArgument("Folder or file not found."),
            _ => new IntranetMcpException(ErrorCodes.NavigationFailed, $"SharePoint answered with HTTP {status}."),
        };
    }

    private static int ErrorCode(string text)
    {
        try
        {
            using var doc = JsonDocument.Parse(text);
            var code = doc.RootElement.GetProperty("odata.error").GetProperty("code").GetString() ?? string.Empty;
            return int.TryParse(code.Split(',')[0], CultureInfo.InvariantCulture, out var n) ? n : 0;
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return 0;
        }
    }

    private sealed record RestRequest(string Op, string Folder, string? Name, string? Content, bool Overwrite);

    private sealed record RestResult(string Text);
}
