using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using UniverseWidgets.Core.Interfaces;
using UniverseWidgets.Core.Models;

namespace UniverseWidgets.Application.Services;

public sealed class SecurityPolicyService : ISecurityPolicyService
{
    private const string FileName = "security-approvals.json";
    private readonly IConfigurationStore _store;
    private readonly List<SecurityApprovalEntry> _entries = new();
    private readonly object _lock = new();

    public SecurityPolicyService(IConfigurationStore store)
    {
        _store = store;
    }

    public bool IsApproved(SecurityPermissionKind kind, string target, string? sha256Digest = null)
    {
        lock (_lock)
        {
            return _entries.Any(e =>
                e.Kind == kind &&
                string.Equals(e.Target, target, StringComparison.OrdinalIgnoreCase) &&
                e.IsApproved &&
                (string.IsNullOrEmpty(sha256Digest) ||
                 string.Equals(e.Sha256Digest, sha256Digest, StringComparison.OrdinalIgnoreCase)));
        }
    }

    public void SetApproval(SecurityPermissionKind kind, string target, string sha256Digest, bool approved, string note = "")
    {
        lock (_lock)
        {
            _entries.RemoveAll(e =>
                e.Kind == kind &&
                string.Equals(e.Target, target, StringComparison.OrdinalIgnoreCase));

            _entries.Add(new SecurityApprovalEntry
            {
                Kind = kind,
                Target = target,
                Sha256Digest = sha256Digest,
                IsApproved = approved,
                UpdatedUtc = DateTimeOffset.UtcNow,
                Note = note
            });
        }
    }

    public IReadOnlyList<SecurityApprovalEntry> GetEntries()
    {
        lock (_lock)
        {
            return _entries.OrderBy(e => e.Kind).ThenBy(e => e.Target, StringComparer.OrdinalIgnoreCase).ToList();
        }
    }

    public void Revoke(string entryId)
    {
        lock (_lock)
        {
            _entries.RemoveAll(e => e.Id == entryId);
        }
    }

    public async Task LoadAsync(CancellationToken ct = default)
    {
        var loaded = await _store.LoadAsync(FileName, new List<SecurityApprovalEntry>(), ct).ConfigureAwait(false);
        lock (_lock)
        {
            _entries.Clear();
            _entries.AddRange(loaded);
        }
    }

    public async Task SaveAsync(CancellationToken ct = default)
    {
        List<SecurityApprovalEntry> snapshot;
        lock (_lock)
        {
            snapshot = _entries.ToList();
        }

        await _store.SaveAsync(FileName, snapshot, ct).ConfigureAwait(false);
    }

    public static string ComputeSha256File(string filePath)
    {
        using var stream = File.OpenRead(filePath);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    public static string ComputeSha256Text(string content)
    {
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content)));
    }
}
