using System.Globalization;
using System.Resources;
using CreatorFlow.Contracts.Projects;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CreatorFlow.IntegrationTests.Shared;

[TestClass]
public class ProjectSettingsContractTests
{
    [TestMethod]
    public void SettingsTabKeys_AreLocalizedForBothLanguages()
    {
        var strings = new ResourceManager("CreatorFlow.Resources.Strings",
            typeof(CreatorFlow.Controls.ScriptEditorControl).Assembly);
        string[] keys =
        [
            "RolesAndPermissions", "Platforms", "Tags", "ChangeRole", "SaveChanges",
            "SettingsRolesIntro", "SettingsRolesOwnerFull", "SettingsRolesManager", "SettingsRolesCreator",
            "SettingsPlatformsIntro", "SettingsPlatformsSaved", "SettingsPlatformNotReady",
            "SettingsTagsIntro", "SettingsTagAdd", "SettingsTagDeleteConfirm", "SettingsTagExists",
            "ViewMembers", "SettingsRolesManageHint", "SettingsTagReadOnly", "SettingsTagEmpty", "SettingsTagCreated", "SettingsTagDeleted",
            "SettingsPlatformsReadOnly", "SettingsPlatformsEmpty", "SettingsPlatformsIntro", "SettingsTabLoading",
            "SettingsSchemaNotReady", "SettingsProjectNotFound", "SettingsApiNotDeployed",
            "SettingsMembersReadOnlyHint", "SettingsInvitationsOwnerOnlyReason", "SettingsInvitationsUnavailable",
            "SettingsInvitationsLoadFailed", "SettingsInvitationsIntro", "NoAccess", "Remove", "InviteExpiryHeading"
        ];
        foreach (var key in keys)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(strings.GetString(key, CultureInfo.GetCultureInfo("vi-VN"))), key);
            Assert.IsFalse(string.IsNullOrWhiteSpace(strings.GetString(key, CultureInfo.GetCultureInfo("en-US"))), key);
        }
    }

    [TestMethod]
    public void Contracts_RoundTrip()
    {
        var platforms = new ProjectPlatformsResponse(4, [new ProjectPlatformItem(1, "TIKTOK", "TikTok", true)]);
        Assert.AreEqual(1, platforms.Platforms.Count);
        Assert.IsTrue(platforms.Platforms[0].Enabled);
        var tags = new ProjectTagsResponse(4, [new ProjectTagItem(9, "Marketing")]);
        Assert.AreEqual("Marketing", tags.Tags[0].Name);
    }
}