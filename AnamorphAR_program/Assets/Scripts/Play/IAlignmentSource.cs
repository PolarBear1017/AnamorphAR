using System;

/// <summary>
/// Điểm nối D → A (UI_Handoff_A.md mục 7): tiến độ khớp của màn ghép hình.
/// Phần A (HUD) chỉ ĐỌC các giá trị này; phần D tính % khớp + thời gian giữ yên rồi cài interface này.
/// Hiện dùng MockPuzzleProgress (thanh kéo giả lập) cho tới khi D xong.
/// </summary>
public interface IAlignmentSource
{
    /// <summary>Mức khớp 0–1, cập nhật mỗi frame (1 = khớp hoàn toàn).</summary>
    float Alignment { get; }

    /// <summary>Đang ở 100% và đang đếm thời gian giữ yên.</summary>
    bool IsHolding { get; }

    /// <summary>Tiến độ giữ yên 0–1 (1 = đã giữ đủ ~1 giây).</summary>
    float HoldProgress { get; }

    /// <summary>D gọi khi đã giữ yên đủ lâu → HUD chuyển sang màn Thành công.</summary>
    event Action OnSolved;

    /// <summary>"Chơi lại từ đầu" trong menu tạm dừng: đưa về 0%, xoá thời gian giữ.</summary>
    void ResetProgress();

    /// <summary>HUD đặt true khi mở menu tạm dừng / hướng dẫn: không đếm giữ yên, không gọi OnSolved.</summary>
    bool Paused { set; }
}
