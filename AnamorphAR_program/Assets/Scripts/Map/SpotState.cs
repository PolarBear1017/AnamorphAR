/// <summary>Trạng thái một điểm phong cảnh trên bản đồ khuôn viên (UI_Handoff_A.md mục 3.6).</summary>
public enum SpotState
{
    Solved,  // đã giải
    Here,    // điểm trước đã giải + đang trong bán kính → chơi được
    Clue,    // điểm trước đã giải, chưa đến nơi → "?"
    Locked   // điểm trước chưa giải
}

/// <summary>Ép trạng thái một điểm để thử nhanh trong Editor (Auto = tính bình thường).</summary>
public enum SpotDebugState
{
    Auto,
    Solved,
    Here,
    Clue,
    Locked
}
