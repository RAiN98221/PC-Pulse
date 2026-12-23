using System.Security.AccessControl;
using PCPulse.Settings;

namespace PCPulse.App.Tests;

[TestClass]
public class ProgramFolderTests
{
    private const string Windows = "S-1-5-18";
    private const string Administrators = "S-1-5-32-544";
    private const string Installer = "S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464";
    private const string Users = "S-1-5-32-545";
    private const string Someone = "S-1-5-21-1111111111-2222222222-3333333333-1001";

    // Program Files as Windows sets it up: everyone may read and run, only Windows and administrators may change.
    private static readonly AccessGrant[] ProgramFiles =
    [
        new(Installer, FileSystemRights.FullControl, Allows: true, OnlyForWhatIsInside: false),
        new(Windows, FileSystemRights.FullControl, Allows: true, OnlyForWhatIsInside: false),
        new(Administrators, FileSystemRights.FullControl, Allows: true, OnlyForWhatIsInside: false),
        new(Users, FileSystemRights.ReadAndExecute | FileSystemRights.Synchronize, Allows: true, OnlyForWhatIsInside: false),
    ];

    [TestMethod]
    public void AFolderOnlyAdministratorsCanChangeIsSafe()
    {
        Assert.IsFalse(ProgramFolder.LetsOthers(Installer, ProgramFiles, ProgramFolder.Changing));
        Assert.IsFalse(ProgramFolder.LetsOthers(Administrators, ProgramFiles, ProgramFolder.Changing));
        Assert.IsFalse(ProgramFolder.LetsOthers(Windows, ProgramFiles, ProgramFolder.Replacing));
    }

    [TestMethod]
    [DataRow(FileSystemRights.WriteData)]
    [DataRow(FileSystemRights.AppendData)]
    [DataRow(FileSystemRights.WriteAttributes)]
    [DataRow(FileSystemRights.Delete)]
    [DataRow(FileSystemRights.DeleteSubdirectoriesAndFiles)]
    [DataRow(FileSystemRights.ChangePermissions)]
    [DataRow(FileSystemRights.TakeOwnership)]
    [DataRow(FileSystemRights.Modify)]
    [DataRow(FileSystemRights.FullControl)]
    [DataRow((FileSystemRights)0x10000000)]
    [DataRow((FileSystemRights)0x40000000)]
    public void AnyoneElseWhoCanChangeItMakesItUnsafe(FileSystemRights rights)
    {
        AccessGrant[] grants = [.. ProgramFiles, new(Someone, rights, Allows: true, OnlyForWhatIsInside: false)];
        Assert.IsTrue(ProgramFolder.LetsOthers(Installer, grants, ProgramFolder.Changing));
    }

    [TestMethod]
    public void AnOwnerWhoIsNotAnAdministratorMakesItUnsafe()
    {
        // An owner can always rewrite the access list, whatever it says now.
        Assert.IsTrue(ProgramFolder.LetsOthers(Someone, ProgramFiles, ProgramFolder.Changing));
        Assert.IsTrue(ProgramFolder.LetsOthers(null, ProgramFiles, ProgramFolder.Changing));
    }

    [TestMethod]
    public void WhatIsRefusedOrOnlyHoldsForWhatIsInsideDoesNotCount()
    {
        AccessGrant[] grants =
        [
            .. ProgramFiles,
            new(Users, FileSystemRights.Modify, Allows: true, OnlyForWhatIsInside: true),
            new(Someone, FileSystemRights.FullControl, Allows: false, OnlyForWhatIsInside: false),
        ];
        Assert.IsFalse(ProgramFolder.LetsOthers(Installer, grants, ProgramFolder.Changing));
    }

    [TestMethod]
    public void AFolderAboveOnlyHasToBeOneThatCannotBeSwapped()
    {
        // The drive lets everyone make folders in it, which doesn't let them replace Program Files.
        AccessGrant[] drive = [.. ProgramFiles, new(Users, FileSystemRights.AppendData, Allows: true, OnlyForWhatIsInside: false)];
        Assert.IsFalse(ProgramFolder.LetsOthers(Installer, drive, ProgramFolder.Replacing));
        Assert.IsTrue(ProgramFolder.LetsOthers(Installer, drive, ProgramFolder.Changing));

        // A user's own folder above the program is another matter: they could rename it away.
        AccessGrant[] profile = [.. ProgramFiles, new(Someone, FileSystemRights.Modify, Allows: true, OnlyForWhatIsInside: false)];
        Assert.IsTrue(ProgramFolder.LetsOthers(Windows, profile, ProgramFolder.Replacing));
    }

    [TestMethod]
    public void AFolderOfWindowsOwnInProgramFilesIsFoundSafe()
    {
        // On every Windows, and small. What PC Pulse's own folder will look like once it is installed.
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Windows NT");
        if (!Directory.Exists(folder))
        {
            Assert.Inconclusive($"{folder} is not on this PC");
        }

        Assert.IsNull(ProgramFolder.FirstUnsafePath(folder));
    }

    [TestMethod]
    public void AFolderOfTheUsersOwnIsFoundUnsafe()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"pcpulse-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        try
        {
            File.WriteAllText(Path.Combine(folder, "reader.exe"), "x");
            Assert.IsNotNull(ProgramFolder.FirstUnsafePath(folder));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }

        Assert.IsNotNull(ProgramFolder.FirstUnsafePath(folder), "a folder that isn't there is not a safe one");
    }
}
