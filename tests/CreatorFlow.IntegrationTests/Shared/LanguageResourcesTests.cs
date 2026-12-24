using System.Collections;
using System.Globalization;
using System.Resources;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CreatorFlow.IntegrationTests.Shared;

[TestClass]
public class LanguageResourcesTests
{
    [TestMethod]
    [DataRow("vi-VN", "Chủ dự án", "Dịch vụ AI chưa được cấu hình.", "Đã chuyển thành nội dung")]
    [DataRow("en-US", "Owner", "The AI service is not configured.", "Converted to content")]
    public void ScreenLabels_UseLocalizedRolesAiErrorsAndIdeaStates(string culture, string owner, string unavailable, string converted)
    {
        var strings = new ResourceManager("CreatorFlow.Resources.Strings", typeof(CreatorFlow.Controls.ScriptEditorControl).Assembly);
        var language = CultureInfo.GetCultureInfo(culture);
        StringAssert.StartsWith(strings.GetString("OwnerProjectPreview", language)!, owner + " · ");
        Assert.AreEqual(unavailable, strings.GetString("AiUnavailableConfig", language));
        Assert.AreEqual(converted, strings.GetString("IdeaConvertedLabel", language));
    }

    [TestMethod]
    [DataRow("Strings.resx")]
    [DataRow("Strings.en-US.resx")]
    public void SourceKeys_AreUniqueIgnoringCase(string file)
    {
        var source = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "ResourceSources", file));
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in source.Root!.Elements("data"))
        {
            string key = entry.Attribute("name")!.Value;
            Assert.IsTrue(keys.Add(key), $"Duplicate resource key in {file}: {key}");
        }
        Assert.IsTrue(keys.Count > 0);
    }

    [TestMethod]
    public void EnglishAndVietnamese_HaveTheSameKeysAndFormatArguments()
    {
        var resources = new ResourceManager("CreatorFlow.Resources.Strings", typeof(CreatorFlow.Controls.ScriptEditorControl).Assembly);
        var vietnamese = resources.GetResourceSet(CultureInfo.InvariantCulture, true, false)!;
        var english = resources.GetResourceSet(CultureInfo.GetCultureInfo("en-US"), true, false)!;
        Assert.IsNotNull(vietnamese);
        Assert.IsNotNull(english);
        Assert.AreEqual(vietnamese.Cast<DictionaryEntry>().Count(), english.Cast<DictionaryEntry>().Count());
        foreach (DictionaryEntry item in vietnamese)
        {
            var key = (string)item.Key;
            var translated = english.GetString(key);
            Assert.IsFalse(string.IsNullOrWhiteSpace(translated), key);
            Assert.AreEqual(System.Text.CompositeFormat.Parse((string)item.Value!).MinimumArgumentCount,
                System.Text.CompositeFormat.Parse(translated!).MinimumArgumentCount, key);
        }
    }
}
