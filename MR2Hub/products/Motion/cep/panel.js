(() => {
    "use strict";
    const status = document.getElementById("status");
    const previewWindows = new Map();
    function setStatus(message) {
        status.textContent = message;
        status.hidden = !message;
    }

    document.querySelectorAll("button[data-tool]").forEach(button => {
        button.addEventListener("click", () => {
            const { tool, settings } = button.dataset;
            const extensionId = "com.mr2.motion." + tool.toLowerCase();
            const cep = window.__adobe_cep__;
            if (cep) {
                try {
                    cep.requestOpenExtension(extensionId, "");
                    setStatus("");
                } catch (error) {
                    setStatus(button.title + " 창을 열지 못했습니다.");
                }
                return;
            }

            let popup = previewWindows.get(tool);
            if (!popup || popup.closed) {
                const url = settings ? "./motion-settings.html?" + settings : "./tools/" + tool + "/index.html";
                const size = settings ? "width=310,height=280" : "width=310,height=370";
                popup = window.open(url, extensionId, "popup," + size + ",resizable=yes,scrollbars=yes");
                if (!popup) {
                    setStatus("브라우저에서 팝업을 허용한 뒤 다시 눌러 주세요.");
                    return;
                }
                previewWindows.set(tool, popup);
            }
            popup.focus();
            setStatus("");
        });
    });
})();
