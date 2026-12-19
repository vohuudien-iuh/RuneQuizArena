namespace RuneMathMage.AI
{
    /// <summary>
    /// Chọn bộ nhận diện khi khởi động: có đủ 3 mô hình .onnx → CNN thật (Inference Engine);
    /// thiếu → giả lập. Trong trận có nút chuyển qua lại để demo.
    /// </summary>
    public static class RecognizerFactory
    {
        static InferenceRecognizer _cnn;
        static SimulatedRecognizer _sim;

        public static InferenceRecognizer Cnn => _cnn ?? (_cnn = InferenceRecognizer.TryCreate());
        public static SimulatedRecognizer Simulated => _sim ?? (_sim = new SimulatedRecognizer());

        public static IGlyphRecognizer Create() => (IGlyphRecognizer)Cnn ?? Simulated;
    }
}
