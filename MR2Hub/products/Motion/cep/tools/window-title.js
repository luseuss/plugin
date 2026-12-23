(() => {
    const cep = window.__adobe_cep__;
    if (cep) cep.invokeSync("setWindowTitle", document.title);

    const heading = document.querySelector("header");
    const preview = document.getElementById("preview");
    heading.parentNode.insertBefore(preview, heading);
    preview.setAttribute("role", "img");
    preview.setAttribute("aria-label", "적용 결과 미리보기");
    heading.querySelector("small").remove();
    const summaries = {
        "MR2 Typography": "글자, 단어, 줄 단위로 텍스트가 등장하거나 퇴장합니다.",
        "MR2 Transition": "겹치는 영상 사이에 디졸브, 밀기, 줌을 적용합니다.",
        "MR2 AutoLayout": "선택한 레이어를 가로, 세로, 격자 또는 원형으로 배열합니다."
    };
    const summary = document.createElement("p");
    summary.textContent = summaries[document.title];
    heading.appendChild(summary);
    const apply = document.getElementById("apply");
    apply.parentNode.insertBefore(document.getElementById("status"), apply);
    apply.textContent = "적용";
})();
