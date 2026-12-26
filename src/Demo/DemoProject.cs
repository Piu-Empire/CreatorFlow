namespace CreatorFlow.Demo;

// Chỉ chứa dữ liệu mẫu. Hai ứng dụng tự ánh xạ khóa mẫu sang ID của kho tương ứng.
internal static class DemoProject
{
    public const string Name = "CreatorFlow Demo Project";
    public const int Owner = 1, Creator = 2, Manager = 3;
    public sealed record Member(int Key, string Role, string Email, string Name);
    public static readonly Member[] Members =
    [
        new(Owner, "Owner", "owner@creatorflow.dev", "Demo Owner"),
        new(Creator, "Creator", "creator@creatorflow.dev", "Demo Creator"),
        new(Manager, "Manager", "manager@creatorflow.dev", "Demo Manager")
    ];

    public static readonly string[] Platforms = ["TikTok", "YouTube", "Facebook", "Instagram"];
    private static readonly string[] Stages = ["Idea", "Script", "Production", "Editing", "Review", "Ready", "Published"];
    private static readonly string[] Topics =
        ["cà phê phin", "chợ sáng", "góc làm việc", "đường phố về đêm", "một ngày ở Hội An"];
    private static readonly string[] Formats =
        ["Hậu trường", "Góc nhìn mới", "Nhật ký", "Chuyện nghề", "Hỏi nhanh", "Một phút khám phá", "Bộ ảnh"];
    private static readonly string[] Priorities = ["Medium", "High", "Low", "Urgent"];

    public sealed record Idea(string Title, string Status, int Author);
    public static IEnumerable<Idea> Ideas()
    {
        string[] series = ["Lên kịch bản", "Chọn góc máy", "Thu âm", "Chỉnh màu", "Thiết kế ảnh bìa"];
        for (int i = 0; i < 25; i++)
            yield return new Idea($"{series[i / 5]} cho chủ đề {Topics[i % 5]}",
                i % 3 == 0 ? "Draft" : "Backlog", Members[i % Members.Length].Key);
    }

    public sealed record Item(int Key, string Title, string Platform, string Priority,
        DateTime? Deadline, DateTime? Planned, string[] History)
    {
        public string Status => History[^1];
        public string Script => Status == "Idea" ? "" : $"Mở đầu: {Title}. Cảnh chính: cận cảnh và lời dẫn. Kết: hỏi ý kiến người xem.";
        public bool Published => Status == "Published";
        public bool Approved => Status is "Ready" or "Published";
    }

    public static IEnumerable<Item> Contents(DateTime today)
    {
        today = today.Date;
        for (int i = 0; i < 35; i++)
        {
            int topic = i / 7, stage = i % 7;
            int? offset = (i % 6) switch { 0 => null, 1 => -1, 2 => 0, 3 => 1, 4 => 2, _ => 3 };
            DateTime? due = stage == 6 ? today.AddDays(-3) :
                offset.HasValue ? today.AddDays(offset.Value) : null;
            DateTime? planned = stage == 6
                ? (topic == 0 ? null : today.AddDays(-1))
                : (topic % 2 == 0 ? null : today.AddDays(4 + topic));
            yield return new Item(i + 1, $"{Formats[stage]} · {Topics[topic]}",
                Platforms[i % Platforms.Length], Priorities[(i + topic) % Priorities.Length],
                due, planned, Stages[..(stage + 1)]);
        }
    }
}
