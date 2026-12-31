mergeInto(LibraryManager.library, {
  BoardRead: function () {
    var value;
    try {
      value = localStorage.getItem('NumberHardwareCalculateEmulator.board');
    } catch (error) { return 0; }
    // 先頭の記号で未保存と空文字を区別する。異常な内容も書き出しまで保存領域に残す。
    var text = value === null ? '-' : '+' + (value.indexOf('\0') < 0 ? value : '');
    var ptr = _malloc(lengthBytesUTF8(text) + 1);
    stringToUTF8(text, ptr, lengthBytesUTF8(text) + 1);
    return ptr;
  },

  BoardWrite: function (text) {
    try {
      localStorage.setItem('NumberHardwareCalculateEmulator.board', UTF8ToString(text));
      return 1;
    } catch (error) { return 0; }
  },

  BoardDownload: function (name, content) {
    try {
      var text = content ? UTF8ToString(content) : localStorage.getItem('NumberHardwareCalculateEmulator.board');
      if (text === null) return 0;
      var a = document.createElement('a');
      a.href = URL.createObjectURL(new Blob([text], {type: 'application/json'}));
      a.download = UTF8ToString(name);
      document.body.appendChild(a);
      a.click();
      a.remove();
      setTimeout(function () { URL.revokeObjectURL(a.href); }, 30000);
      return 1;
    } catch (error) { return 0; }
  },

  BoardChoose: function (target) {
    var receiver = UTF8ToString(target);
    var input = document.createElement('input');
    input.type = 'file';
    input.accept = '.json,application/json';
    input.onchange = function () {
      var file = input.files[0];
      if (!file) return;
      function fail() { SendMessage(receiver, 'FileError'); }
      if (file.size > 400000) { fail(); return; }
      file.arrayBuffer().then(function (bytes) {
        var text = new TextDecoder('utf-8', {fatal:true}).decode(bytes);
        if (text.indexOf('\0') >= 0) fail();
        else SendMessage(receiver, 'FileOpened', text);
      }).catch(fail);
    };
    input.click();
  }
});
