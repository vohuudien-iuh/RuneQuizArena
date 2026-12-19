using UnityEngine;

namespace RuneMathMage.Hand
{
    /// <summary>21 khớp bàn tay theo chuẩn MediaPipe Hands.</summary>
    public enum HandJoint
    {
        Wrist = 0,
        ThumbCmc, ThumbMcp, ThumbIp, ThumbTip,
        IndexMcp, IndexPip, IndexDip, IndexTip,
        MiddleMcp, MiddlePip, MiddleDip, MiddleTip,
        RingMcp, RingPip, RingDip, RingTip,
        PinkyMcp, PinkyPip, PinkyDip, PinkyTip
    }

    /// <summary>Một khung xương bàn tay tại một thời điểm (chỉ theo dõi 1 tay).</summary>
    public struct HandFrame
    {
        public const int JointCount = 21;

        public bool detected;
        /// <summary>
        /// Toạ độ trên ảnh camera: x, y ∈ [0,1] (gốc TRÊN-TRÁI, đã lật gương nếu camera trước), z = độ sâu tương đối
        /// (cùng đơn vị với x; âm = gần camera hơn cổ tay). Nguồn AR/XR sau này có thể điền toạ độ màn hình tương ứng.
        /// </summary>
        public Vector3[] joints;
        /// <summary>Toạ độ 3D thật (mét), gốc gần tâm bàn tay — dùng cho cử chỉ không phụ thuộc khoảng cách tới camera.</summary>
        public Vector3[] worldJoints;
        public float presence;    // xác suất có bàn tay (0..1)
        public float handedness;  // xác suất là tay phải (0..1) — chỉ để hiển thị
        public float inferenceMs; // thời gian chạy model cho khung này
        public bool fromDetector; // true: chạy cả model tìm tay; false: bám theo vùng tay khung trước (nhanh hơn)
        public int frameIndex;

        public Vector3 Joint(HandJoint j) => joints[(int)j];
        public Vector3 World(HandJoint j) => worldJoints != null ? worldJoints[(int)j] : joints[(int)j];

        /// <summary>Các đoạn nối để vẽ khung xương.</summary>
        public static readonly int[,] Bones =
        {
            { 0, 1 }, { 1, 2 }, { 2, 3 }, { 3, 4 }, { 0, 5 }, { 5, 6 }, { 6, 7 }, { 7, 8 }, { 5, 9 }, { 9, 10 }, { 10, 11 },
            { 11, 12 }, { 9, 13 }, { 13, 14 }, { 14, 15 }, { 15, 16 }, { 13, 17 }, { 0, 17 }, { 17, 18 }, { 18, 19 }, { 19, 20 }
        };
    }

    /// <summary>
    /// Nguồn dữ liệu bàn tay — LỚP TRUNG GIAN để game không phụ thuộc thiết bị:
    ///   • BlazeHandTracker   — webcam + MediaPipe Hands (BlazeHand) chạy bằng Unity Inference Engine (hiện tại)
    ///   • (sau này) AR phone — camera điện thoại qua AR Foundation + cùng model
    ///   • (sau này) XR Hands — hand tracking 3D có sẵn của kính AR/VR (Quest, Vision Pro…)
    /// Cử chỉ, vẽ, nhận diện CNN và chiến đấu chỉ đọc HandFrame nên dùng lại nguyên vẹn.
    /// </summary>
    public interface IHandTracker
    {
        string Name { get; }
        bool IsRunning { get; }
        string Status { get; }          // thông báo cho người chơi (đang mở camera, không có camera…)
        HandFrame Latest { get; }
        Texture CameraTexture { get; }  // ảnh camera để xem trước (có thể null)
        bool Mirrored { get; }          // ảnh xem trước cần lật gương không
        void StartTracking();
        void StopTracking();
    }
}
