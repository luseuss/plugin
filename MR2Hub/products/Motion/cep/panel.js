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

    const search = get("gallery-search");
    const category = get("gallery-category");
    const categoryLabels = new Map(Array.from(category.options, option => [option.value, option.textContent]));
    const cards = Array.from(document.querySelectorAll(".card"));
    function filterGallery() {
        const query = search.value.trim().toLocaleLowerCase().split(/\s+/).filter(Boolean);
        cards.forEach(card => {
            const text = (card.textContent + " " + categoryLabels.get(card.dataset.category)).toLocaleLowerCase();
            card.hidden = (category.value && category.value !== card.dataset.category) ||
                !query.every(term => text.includes(term));
        });
        get("gallery-empty").hidden = cards.some(card => !card.hidden);
    }
    search.addEventListener("input", filterGallery);
    category.addEventListener("change", filterGallery);

    function drawPreview(canvas) {
        const ctx = canvas.getContext("2d");
        const { width, height } = canvas;
        const type = canvas.dataset.preview;
        function fill(color, x, y, w, h) {
            ctx.fillStyle = color;
            ctx.fillRect(x, y, w, h);
        }
        function path(color, points) {
            ctx.fillStyle = color;
            ctx.beginPath();
            points.forEach(([x, y], index) => index ? ctx.lineTo(x, y) : ctx.moveTo(x, y));
            ctx.closePath();
            ctx.fill();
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
        case "Typography":
            ctx.font = '700 53px "Segoe UI", sans-serif';
            ctx.textBaseline = "top";
            ctx.textAlign = "center";
            ["#567269", "#7b9587", "#edf0e2"].forEach((color, i) => {
                ctx.fillStyle = color;
                ctx.fillText("MOTION", 200, 38 + 13 * i);
            });
            break;
        case "Transition":
            fill("#bb8c7e", 0, 0, 200, 148);
            fill("#92a8a1", 200, 0, 200, 148);
            circle("#f0d4af", 82, 43, 17);
            circle("#e0e6d5", 317, 41, 17);
            path("#564f50", [[0,112],[67,61],[118,91],[158,52],[200,79],[200,148],[0,148]]);
            path("#425b55", [[200,110],[277,67],[319,83],[365,46],[400,79],[400,148],[200,148]]);
            fill("#e7e9df", 199, 0, 2, 148);
            circle("#e7e9df", 200, 74, 12);
            path("#394642", [[197,69],[205,74],[197,79]]);
            break;
        case "AutoLayout":
            for (let i = 0; i < 12; i++) {
                const color = ["#dfd8c0", "#9fae9e", "#6f8c82", "#bfccbb"][i % 4];
                fill(color, 91 + (i % 4) * 57, 25 + Math.floor(i / 4) * 34, 47, 27);
            }
            break;
        }
    }
    document.querySelectorAll("canvas[data-preview]").forEach(drawPreview);

    const previewWindows = new Map();

    document.querySelectorAll("button[data-tool]").forEach(button => {
        button.addEventListener("click", () => {
            const tool = button.dataset.tool;
            const extensionId = "com.mr2.motion." + tool.toLowerCase();
            const cep = window.__adobe_cep__;
            if (cep) {
                try {
                    cep.requestOpenExtension(extensionId, "");
                } catch (error) {
                    setStatus(tool + " 창을 열지 못했습니다. MR2 Motion을 다시 열어 주세요.");
                }
                return;
            }

            let popup = previewWindows.get(tool);
            if (!popup || popup.closed) {
                popup = window.open("./tools/" + tool + "/index.html", extensionId,
                    "popup,width=400,height=520,resizable=yes,scrollbars=yes");
                if (!popup) {
                    setStatus("브라우저에서 팝업을 허용한 뒤 다시 눌러 주세요.");
                    return;
                }
                previewWindows.set(tool, popup);
            }
            popup.focus();
            if (!busy) setStatus("");
        });
    });
})();
