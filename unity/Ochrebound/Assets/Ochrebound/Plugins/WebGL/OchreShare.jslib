// Keep a Postcard on the web (owner, 28 Nov 2026): the PNG bytes Unity rendered become a Blob the browser saves as a
// download. Works inside an iframe (itch.io and other portals) because it never touches window.top.
mergeInto(LibraryManager.library, {
  OchreDownloadPng: function (data, length, name) {
    try {
      var bytes = new Uint8Array(HEAPU8.buffer, data, length).slice();
      var blob = new Blob([bytes], { type: "image/png" });
      var url = URL.createObjectURL(blob);
      var a = document.createElement("a");
      a.href = url; a.download = UTF8ToString(name); a.rel = "noopener";
      document.body.appendChild(a); a.click(); a.remove();
      setTimeout(function () { URL.revokeObjectURL(url); }, 4000);
      return 1;
    } catch (e) { console.warn("Ochrebound: the postcard download failed", e); return 0; }
  },
});
