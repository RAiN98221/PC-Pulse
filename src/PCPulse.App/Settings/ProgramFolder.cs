using System.Security;
using System.Security.AccessControl;
using System.Security.Principal;

namespace PCPulse.Settings;

/// <summary>One entry of a file's or a folder's access list, as far as the check below needs it.</summary>
internal readonly record struct AccessGrant(string Sid, FileSystemRights Rights, bool Allows, bool OnlyForWhatIsInside);

/// <summary>
/// Whether the folder PC Pulse runs from can only be changed by administrators. The sensor reader
/// is started from that folder with administrator rights, so if any program of the user's could
/// replace it, or put a file beside it, that program would get those rights with the next
/// approved prompt. PC Pulse therefore asks for nothing from a folder that is not safe.
/// This is a guard against an unsafe place, not against a PC Pulse that was itself replaced.
/// </summary>
internal static class ProgramFolder
{
    // Rights as Windows stores them when an entry was written in general terms.
    private const FileSystemRights GenericAll = (FileSystemRights)0x10000000;
    private const FileSystemRights GenericWrite = (FileSystemRights)0x40000000;

    /// <summary>What lets someone take a folder away and put another in its place.</summary>
    internal const FileSystemRights Replacing =
        FileSystemRights.Delete | FileSystemRights.DeleteSubdirectoriesAndFiles | FileSystemRights.ChangePermissions
        | FileSystemRights.TakeOwnership | GenericAll;

    /// <summary>What lets someone change a file or a folder, or add to it.</summary>
    internal const FileSystemRights Changing =
        Replacing | FileSystemRights.WriteData | FileSystemRights.AppendData | FileSystemRights.WriteExtendedAttributes
        | FileSystemRights.WriteAttributes | GenericWrite;

    // Windows itself, the administrators, and the installer service that owns Windows' own folders.
    private static readonly string[] Trusted =
    [
        "S-1-5-18",
        "S-1-5-32-544",
        "S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464",
    ];

    internal static bool IsTrusted(string? sid) => sid is not null && Array.IndexOf(Trusted, sid) >= 0;

    /// <summary>Whether someone other than Windows and the administrators owns the item or holds any of the rights.</summary>
    internal static bool LetsOthers(string? owner, IEnumerable<AccessGrant> grants, FileSystemRights rights) =>
        !IsTrusted(owner)
        || grants.Any(grant => grant.Allows && !grant.OnlyForWhatIsInside && !IsTrusted(grant.Sid) && (grant.Rights & rights) != 0);

    /// <summary>
    /// The first place that someone other than an administrator can change: the folder, anything
    /// in it, or a folder above it that could be swapped for another. Null when the folder is safe.
    /// A place that can't be examined counts as unsafe.
    /// </summary>
    public static string? FirstUnsafePath(string folder)
    {
        try
        {
            var root = new DirectoryInfo(Path.GetFullPath(folder));
            if (!root.Exists || IsUnsafe(root, Changing))
            {
                return root.FullName;
            }

            foreach (var entry in root.EnumerateFileSystemInfos("*", SearchOption.AllDirectories))
            {
                if (IsUnsafe(entry, Changing))
                {
                    return entry.FullName;
                }
            }

            for (var above = root.Parent; above is not null; above = above.Parent)
            {
                // A drive itself can't be deleted or renamed, whatever its list says.
                if (IsUnsafe(above, above.Parent is null ? Replacing & ~FileSystemRights.Delete : Replacing))
                {
                    return above.FullName;
                }
            }

            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException or SystemException)
        {
            return folder;
        }
    }

    private static bool IsUnsafe(FileSystemInfo item, FileSystemRights rights)
    {
        const AccessControlSections Sections = AccessControlSections.Access | AccessControlSections.Owner;
        FileSystemSecurity security = item is DirectoryInfo directory
            ? directory.GetAccessControl(Sections)
            : ((FileInfo)item).GetAccessControl(Sections);
        var grants = security.GetAccessRules(includeExplicit: true, includeInherited: true, typeof(SecurityIdentifier))
            .Cast<FileSystemAccessRule>()
            .Select(static rule => new AccessGrant(
                rule.IdentityReference.Value,
                rule.FileSystemRights,
                rule.AccessControlType == AccessControlType.Allow,
                rule.PropagationFlags.HasFlag(PropagationFlags.InheritOnly)));
        return LetsOthers(security.GetOwner(typeof(SecurityIdentifier))?.Value, grants, rights);
    }
}
