// Chọn file đề Word / Excel ngay trong game bản web: kéo thả file vào khung game, hoặc bấm nút để mở hộp chọn file.
// Trình duyệt chỉ cho mở hộp chọn file trong lúc người dùng đang bấm, nên game gọi RuneFileArm() lúc NHẤN nút
// và hộp chọn mở ra ở lúc NHẢ chuột / ngón tay của chính cú bấm đó.
// Trạng thái (RuneFileState): 0 không có gì · 1 đang chọn · 2 đã có file (lấy bằng RuneFileName / RuneFileBase64).
mergeInto(LibraryManager.library, {
  RuneFileInit: function () {
    if (window.runePick) return;
    var st = window.runePick = { state: 0, name: '', b64: '', input: null };
    function take(f) {
      if (!f) { if (st.state === 1) st.state = 0; return; }
      if (f.size > 8 * 1024 * 1024) { st.state = 2; st.name = '!Tệp lớn quá 8 MB.'; st.b64 = ''; return; }
      var r = new FileReader();
      r.onload = function () {
        var bytes = new Uint8Array(r.result), bin = '', step = 0x8000;
        for (var i = 0; i < bytes.length; i += step) bin += String.fromCharCode.apply(null, bytes.subarray(i, i + step));
        st.b64 = btoa(bin); st.name = f.name; st.state = 2;
      };
      r.onerror = function () { st.state = 2; st.name = '!Không đọc được tệp.'; st.b64 = ''; };
      r.readAsArrayBuffer(f);
    }
    var input = document.createElement('input');
    input.type = 'file';
    input.accept = '.docx,.xlsx,.doc,.xls';
    input.style.display = 'none';
    input.addEventListener('change', function () { take(input.files && input.files[0]); input.value = ''; });
    input.addEventListener('cancel', function () { if (st.state === 1) st.state = 0; });
    document.body.appendChild(input);
    st.input = input;
    // Kéo thả: nhận ở cả trang (khung game chiếm gần hết trang)
    document.addEventListener('dragover', function (e) { e.preventDefault(); });
    document.addEventListener('drop', function (e) {
      e.preventDefault();
      if (st.armedDrop && e.dataTransfer && e.dataTransfer.files && e.dataTransfer.files.length) take(e.dataTransfer.files[0]);
    });
  },
  RuneFileAcceptDrop: function (on) {
    if (window.runePick) window.runePick.armedDrop = !!on;
  },
  RuneFileArm: function () {
    var st = window.runePick;
    if (!st) return;
    function open() {
      document.removeEventListener('pointerup', open, true);
      document.removeEventListener('touchend', open, true);
      st.state = 1;
      st.input.click();
    }
    document.addEventListener('pointerup', open, true);
    document.addEventListener('touchend', open, true);
  },
  RuneFileState: function () { return window.runePick ? window.runePick.state : 0; },
  RuneFileName: function () {
    var s = window.runePick ? window.runePick.name : '';
    var n = lengthBytesUTF8(s) + 1, p = _malloc(n);
    stringToUTF8(s, p, n);
    return p;
  },
  RuneFileBase64: function () {
    var s = window.runePick ? window.runePick.b64 : '';
    var n = lengthBytesUTF8(s) + 1, p = _malloc(n);
    stringToUTF8(s, p, n);
    return p;
  },
  RuneFileClear: function () {
    var st = window.runePick;
    if (st) { st.state = 0; st.name = ''; st.b64 = ''; }
  }
});
