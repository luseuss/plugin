(() => {
    "use strict";

    const status = document.getElementById("status");
    function setStatus(message) {
        status.hidden = !message;
        status.textContent = message;
    }
    let busy = false;
    const get = id => document.getElementById(id);

    function run(target, args) {
        if (busy) return;
        const cep = window.__adobe_cep__;
        if (!cep) {
            setStatus("적용하려면 After Effects에서 패널을 여세요.");
            return;
        }

        const buttons = Array.from(document.querySelectorAll('button[type="submit"]'));
        function finish(message) {
            busy = false;
            buttons.forEach(button => { button.disabled = false; });
            setStatus(message);
        }

        busy = true;
        buttons.forEach(button => { button.disabled = true; });
        setStatus("적용 중…");
        const command = target + "(" + args.map(value => JSON.stringify(value)).join(",") + ")";
        try {
            cep.evalScript(command, result => {
                finish(!result || result === "EvalScript error." ?
                    "AE에서 작업을 실행하지 못했습니다. 패널을 다시 열어 주세요." : result);
            });
        } catch (error) {
            finish("AE와 연결하지 못했습니다. 패널을 다시 열어 주세요.");
        }
    }

    get("ease").addEventListener("submit", event => {
        event.preventDefault();
        run("MR2MotionPanel.ease", [get("ease-mode").value, get("influence").valueAsNumber]);
    });
    get("stagger").addEventListener("submit", event => {
        event.preventDefault();
        run("MR2MotionPanel.stagger", [
            get("frame-gap").valueAsNumber,
            get("layer-order").value === "bottom"
        ]);
    });

    const cep = window.__adobe_cep__;
    const tool = cep ? cep.getExtensionId().split(".").pop() : window.location.search.slice(1);
    const form = tool === "ease" ? get("ease") : tool === "stagger" ? get("stagger") : null;
    if (!form) return;
    form.hidden = false;
    document.title = "MR2 " + form.querySelector("h2").textContent;
    if (cep) cep.invokeSync("setWindowTitle", document.title);

    function drawPreview(canvas) {
        const ctx = canvas.getContext("2d");
        const { width, height } = canvas;
        const type = canvas.dataset.preview;
        function fill(color, x, y, w, h) {
            ctx.fillStyle = color;
            ctx.fillRect(x, y, w, h);
        }
        function circle(color, x, y, radius) {
            ctx.fillStyle = color;
            ctx.beginPath();
            ctx.arc(x, y, radius, 0, Math.PI * 2);
            ctx.fill();
        }
        const ground = ctx.createLinearGradient(0, 0, width, height);
        ground.addColorStop(0, "#202623");
        ground.addColorStop(1, "#3d4640");
        fill(ground, 0, 0, width, height);

        switch (type) {
        case "ease":
            for (let x = 45; x < width; x += 44) fill("#4d5953", x, 24, 1, 100);
            for (let y = 24; y <= 124; y += 25) fill("#4d5953", 45, y, 308, 1);
            ctx.beginPath();
            ctx.moveTo(47, 114);
            ctx.bezierCurveTo(154, 114, 247, 33, 353, 33);
            ctx.strokeStyle = "#e4e9dd";
            ctx.lineWidth = 3;
            ctx.stroke();
            circle("#e4e9dd", 47, 114, 4);
            circle("#e4e9dd", 353, 33, 4);
            break;
        case "stagger":
            for (let x = 44; x < width - 30; x += 30) fill("#4b5851", x, 24, 1, 100);
            for (let i = 0; i < 3; i++) {
                fill("#5c6660", 44, 33 + 32 * i, 296, 16);
                fill(["#cad3c3", "#a8b6a9", "#8c9d91"][i], 51 + 42 * i, 33 + 32 * i, 180, 16);
            }
            break;
        }
    }
    drawPreview(form.querySelector("canvas"));
})();
