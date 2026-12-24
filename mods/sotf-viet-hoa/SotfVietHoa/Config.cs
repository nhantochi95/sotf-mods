using RedLoader;

namespace SotfVietHoa;

public static class Config
{
    public static ConfigCategory Category { get; private set; } = null!;
    public static ConfigEntry<bool> Enabled { get; private set; } = null!;
    public static ConfigEntry<bool> FontFallback { get; private set; } = null!;
    public static ConfigEntry<string> CustomFontPath { get; private set; } = null!;

    public static void Init()
    {
        Category = ConfigSystem.CreateFileCategory("SotfVietHoa", "SotfVietHoa", "SotfVietHoa.cfg");
        Enabled = Category.CreateEntry(
            "enabled",
            true,
            "Bật Việt hóa",
            "Ghi đè văn bản giao diện, vật phẩm, sách bản vẽ và phụ đề sang tiếng Việt lúc chạy.");
        FontFallback = Category.CreateEntry(
            "font_fallback",
            true,
            "Phông dự phòng tiếng Việt",
            "Tự động tạo phông SDF tiếng Việt (Segoe UI / Arial) để tránh lỗi ô vuông trên menu, nút bấm và phụ đề.");
        CustomFontPath = Category.CreateEntry(
            "custom_font_path",
            "",
            "Đường dẫn phông .ttf tùy chọn",
            "Để trống để dùng Segoe UI của Windows. Có thể nhập đường dẫn file .ttf có dấu tiếng Việt (Roboto, Noto Sans...).");
    }
}
