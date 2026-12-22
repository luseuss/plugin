(function (host) {
    var panel=host instanceof Panel ? host : new Window("palette","MR2 WIP Studio  0.1.3",undefined,{resizeable:true});
    panel.orientation="column";
    panel.alignChildren="fill";
    panel.margins=16;
    var layout=panel.add("dropdownlist",undefined,["상하 비교  /  완성본 + 작업 화면","작업 화면만"]);
    layout.selection=0;
    function check(text, state) {
        var box=panel.add("checkbox",undefined,text);
        box.value=state;
        return box;
    }
    var selected=check("선택한 레이어만 표시",false);
    var space=check("3D 레이어 표시 (활성 카메라)",true);
    var nested=check("프리컴프 내부 레이어 표시",true);
    var hidden=check("숨긴 레이어 포함",false);
    var guides=check("가이드 레이어 포함",false);
    var bounds=check("레이어 경계선",true);
    var handles=check("경계 핸들",true), anchors=check("앵커 포인트",true), motion=check("이동 경로",true);
    var row=panel.add("group");
    row.add("statictext",undefined,"두께 px");
    var width=row.add("edittext",undefined,"1.5"); width.characters=4;
    row.add("statictext",undefined,"불투명도 %");
    var opacity=row.add("edittext",undefined,"85"); opacity.characters=4;
    var markerRow=panel.add("group");
    markerRow.add("statictext",undefined,"핸들·앵커 기준 크기 px (0 = 자동)");
    var marker=markerRow.add("edittext",undefined,"0"); marker.characters=4;
    var run=panel.add("button",undefined,"작업 영역으로 WIP 생성");
    var status=panel.add("edittext",undefined,"원본 컴포지션을 열고 작업 영역을 지정하세요.",{multiline:true,readonly:true,scrolling:true});
    status.preferredSize=[360,112];
    run.onClick=function(){
        try {
            status.text=mr2Wip(layout.selection.index===0,selected.value,handles.value,anchors.value,motion.value,Number(width.text),Number(opacity.text),Number(marker.text),bounds.value,hidden.value,guides.value,nested.value,space.value).replace(/\n/g,"\r\n");
        } catch(e) { status.text=e.toString(); }
    };
    panel.onResizing=panel.onResize=function(){this.layout.resize();};
    panel.layout.layout(true);
    if (panel instanceof Window) {panel.center();panel.show();}
})(this);
