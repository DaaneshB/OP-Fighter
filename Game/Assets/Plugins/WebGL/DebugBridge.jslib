mergeInto(LibraryManager.library, {
  // Called by DebugBridge.cs every simulated frame. The browser test reads window.opfState.
  OPF_PublishState: function (ptr) {
    var json = UTF8ToString(ptr);
    try { window.opfState = JSON.parse(json); } catch (e) { window.opfStateError = String(e); }
  }
});
