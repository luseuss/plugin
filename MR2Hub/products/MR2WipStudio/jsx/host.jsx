// MR2 WIP Studio 0.1.3 / ExtendScript ES3
function mr2Wip(split, selected, handles, anchors, motion, stroke, opacity, marker, bounds, includeHidden, includeGuides, nested, include3D) {
    if (marker === undefined) marker=0;
    if (bounds === undefined) bounds=true;
    var src = app.project.activeItem;
    if (!(src instanceof CompItem)) return "오류 · 컴포지션을 먼저 열어 주세요.";
    var start = src.workAreaStart, dur = src.workAreaDuration, end = start + dur;
    var W = src.width, H = src.height, items = [], targets = [], skipped = 0;
    var i, notes=[], list = selected ? src.selectedLayers : null;
    if (split && H > 15000) return "오류 · 높이 제한을 초과합니다. 작업 화면만 선택하세요.";
    if (!bounds && !handles && !anchors && !motion) return "오류 · 표시 항목을 하나 이상 선택하세요.";
    if (!(marker===0 || (marker>=2 && marker<=80))) return "오류 · 표시 크기는 0(자동) 또는 2~80px입니다.";
    if (!(dur > 0 && stroke >= .25 && stroke <= 10 && opacity >= 1 && opacity <= 100))
        return "오류 · 작업 영역과 표시 설정을 확인하세요.";
    function exclude(name, why) {
        skipped++;
        notes.push(name+" · "+why);
    }
    function report(message) {
        return message+(notes.length ? "\n"+notes.join("\n") : "");
    }
    function plane3D(l) {
        return !!(l.threeDLayer || (l.matchName==="ADBE Text Layer" && l.threeDPerChar));
    }
    function spatial(l) {
        for (var p=l;p;p=p.parent) if (plane3D(p)) return true;
        return false;
    }
    function reason(layer) {
        if (layer.matchName==="ADBE Camera Layer" || layer.matchName==="ADBE Light Layer")
            return "카메라·조명은 표시 대상에서 제외";
        if (layer.matchName==="ADBE 3D Model Layer") return "3D 모델 외곽은 미지원";
        var kind=layer.matchName;
        var graphic=kind==="ADBE Text Layer" || kind==="ADBE Vector Layer" ||
            (typeof TextLayer!=="undefined" && layer instanceof TextLayer) ||
            (typeof ShapeLayer!=="undefined" && layer instanceof ShapeLayer);
        if (!(layer instanceof AVLayer || graphic || kind==="ADBE AV Layer"))
            return "지원하지 않는 레이어 ("+(kind || "카메라·조명 등")+")";
        if (layer.guideLayer && !includeGuides) return "가이드 레이어 · 가이드 포함 옵션 확인";
        if (!layer.nullLayer && !graphic && !layer.hasVideo) return "영상이 없는 레이어";
        if (!layer.nullLayer && !layer.enabled && !includeHidden) return "눈 아이콘 꺼짐 · 숨긴 레이어 포함 옵션 확인";
        if (include3D===false && spatial(layer)) return "3D 레이어 또는 3D 부모 · 3D 표시 꺼짐";
        return "";
    }
    if (selected && !list.length) return "오류 · 선택한 레이어가 없습니다. 원본에서 레이어를 선택하거나 선택 제한을 끄세요.";
    // Keep each precomp instance separate, even when several layers share a source.
    function visit(layer,chain,prefix,offset,rate,from,to,remapped) {
        var name=prefix+"["+layer.index+"] "+layer.name;
        try {
            var why=reason(layer);
            if (why) { exclude(name,why);return; }
            if (!remapped) {
                var a=offset+rate*layer.inPoint,b=offset+rate*layer.outPoint;
                from=Math.max(from,Math.min(a,b));
                to=Math.min(to,Math.max(a,b));
                if (to<=from) { exclude(name,"작업 영역 밖");return; }
            }
            var target={layer:layer,space:spatial(layer)||(chain.length>0 && chain[chain.length-1].space),chain:chain,name:name,from:from,to:to,offset:offset,rate:rate,remapped:remapped};
            targets.push(target);
            if (layer.matchName==="ADBE Text Layer" && layer.threeDPerChar)
                notes.push(name+" · 문자별 3D는 텍스트 전체 평면으로 표시");
            if (nested===false || !layer.source || !(layer.source instanceof CompItem)) return;
            var child=layer.source;
            if (layer.collapseTransformation) notes.push(name+" · 변형 축소 내부는 평면 좌표로 근사");
            var next=chain.concat([{index:layer.index,plane:plane3D(layer),space:target.space,collapse:!!layer.collapseTransformation}]);
            var shift=offset+rate*layer.startTime, speed=rate*layer.stretch/100;
            var dynamic=remapped || layer.timeRemapEnabled || speed<=0;
            if (dynamic && !remapped && motion) notes.push(name+" · 시간 재매핑·역재생 내부는 이동 경로 생략");
            for (var j=1;j<=child.numLayers;j++)
                visit(child.layer(j),next,name+" / ",shift,speed,from,to,dynamic);
        } catch(scanError) { exclude(name,"속성 확인 실패 · "+scanError.toString()); }
    }
    for (i=1; i <= (selected ? list.length : src.numLayers); i++)
        visit(selected ? list[i-1] : src.layer(i),[],"",0,1,start,end,false);
    if (!targets.length) return report("오류 · 표시할 레이어가 없습니다. 제외 "+skipped+"개");
    var folder, wip, result, paths = 0, spatialCount=0;
    function comp(name, height) {
        var c = app.project.items.addComp(name,W,height,src.pixelAspect,dur,src.frameRate);
        items.push(c);
        c.parentFolder = folder;
        c.bgColor = src.bgColor;
        return c;
    }
    function place(c, source, offset, y) {
        var a = c.layers.add(source);
        a.startTime = 0 - offset;
        a.inPoint = 0;
        a.outPoint = dur;
        var tr=a.property("ADBE Transform Group");
        tr.property("ADBE Anchor Point").setValue([source.width/2,source.height/2]);
        tr.property("ADBE Position").setValue([W/2,y]);
        return a;
    }
    function bind(p, expr) {
        p.expression=expr;
        if (p.expressionError) throw Error(p.expressionError);
    }
    function draw(target,s) {
        var layer=target.layer;
        var n=layer.nullLayer;
        s.name=(target.space?"[3D] ":"")+target.name;
        s.label=layer.label;
        s.inPoint=Math.max(0,target.from-start);
        s.outPoint=Math.min(dur,target.to-start);
        var tr=s.property("ADBE Transform Group");
        tr.property("ADBE Anchor Point").setValue([0,0]);
        tr.property("ADBE Position").setValue([0,0]);
        tr.property("ADBE Opacity").setValue(opacity);
        var root=s.property("ADBE Root Vectors Group");
        // Time travels from the root down to the child. Points travel back out.
        var pre="var base=thisComp.layer(thisComp.numLayers),now=base.sourceTime(time);";
        var owner="base",clock="now",map="",back="",visible="true";
        for(var z=0;z<target.chain.length;z++){
            var ref="pc"+z, local="u"+z, step=target.chain[z];
            pre+="var "+ref+"="+owner+".source.layer("+step.index+");";
            visible+="&&"+clock+">="+ref+".inPoint&&"+clock+"<"+ref+".outPoint";
            map+="var "+local+"=u;u="+ref+".sourceTime(u);";
            // A regular precomp is a flat image. A collapsed 3D boundary passes world depth.
            var lift=step.plane ? (step.collapse?"[a[0],a[1],a.length>2?a[2]:0]":"[a[0],a[1],0]") : "[a[0],a[1]]";
            var up=z>0 && target.chain[z-1].collapse && target.chain[z-1].plane;
            back="a="+ref+(up?".toWorld(":".toComp(")+lift+","+local+");"+back;
            clock=ref+".sourceTime("+clock+")";
            owner=ref;
        }
        pre+="var L="+owner+".source.layer("+layer.index+"),t="+clock+";";
        if(target.remapped)bind(tr.property("ADBE Opacity"),pre+"("+visible+"&&t>=L.inPoint&&t<L.outPoint)?value:0;");
        var outer=target.chain.length ? target.chain[target.chain.length-1] : null;
        var convert=outer && outer.collapse && outer.plane ? "toWorld" : "toComp";
        var point=plane3D(layer) ? "[x,y,0]" : "[x,y]";
        pre+="function projectPoint(u,pt){"+map+"var a=L."+convert+"(pt||L.anchorPoint.valueAtTime(u),u);"+back+
             "return [a[0],a[1]];}function P(x,y){return projectPoint(now,"+point+");}function A(u){return projectPoint(u,null);}";
        var rect=n ? "var x=0,y=0,w=100,h=100;" :
            "var r=L.sourceRectAtTime(t,false),x=r.left,y=r.top,w=r.width,h=r.height;";
        function path(name,expr) {
            var g=root.addProperty("ADBE Vector Shape - Group");
            g.name=name;
            bind(g.property("ADBE Vector Shape"),pre+expr);
        }
        if (bounds) path("Bounds",rect+"createPath([P(x,y),P(x+w,y),P(x+w,y+h),P(x,y+h)],[],[],true);");
        var size=marker ? marker/2 : Math.max(3,stroke*2.3);
        if (handles) {
            for (var j=0;j<9;j++) {
                if (j===4) continue;
                path("Handle "+(j+1),rect+"var q=P(x+w*"+(j%3/2)+",y+h*"+(Math.floor(j/3)/2)+"),a=q[0],b=q[1],d="+size+";"+
                    "createPath([[a-d,b-d],[a+d,b-d],[a+d,b+d],[a-d,b+d]],[],[],true);");
            }
        }
        if (anchors) path("Anchor","var q=A(now),a=q[0],b=q[1],d="+(size*2.2)+";"+
            "createPath([[a-d,b],[a+d,b],[a,b],[a,b-d],[a,b+d]],[],[],false);");
        var pos=layer.property("ADBE Transform Group").property("ADBE Position");
        var moving=pos.isTimeVarying || layer.parent;
        if (pos.dimensionsSeparated) moving=moving || pos.getSeparationFollower(0).isTimeVarying || pos.getSeparationFollower(1).isTimeVarying;
        if (pos.dimensionsSeparated && layer.threeDLayer && !moving)
            moving=pos.getSeparationFollower(2).isTimeVarying;
        // Even a stationary 3D point can move across the frame when the camera moves.
        if (target.space && (target.chain.length || (layer.containingComp && layer.containingComp.activeCamera)))
            moving=true;
        if (motion && moving && !target.remapped) {
            // Include the last visible frame even when a layer ends between frames.
            var frame=src.frameDuration;
            var a0=start+Math.ceil(s.inPoint/frame-1e-6)*frame;
            var a1=start+(Math.ceil(s.outPoint/frame-1e-6)-1)*frame;
            if (a1>a0) {
                var count=Math.min(120,Math.max(1,Math.ceil((a1-a0)/src.frameDuration)));
                path("Motion","var pts=[];for(var k=0;k<="+count+";k++)pts.push(A("+a0+"+"+(a1-a0)+"*k/"+count+"));createPath(pts,[],[],false);");
                if (!pos.dimensionsSeparated && pos.numKeys <= 60) {
                    for (var k=1;k<=pos.numKeys;k++) {
                        var u=target.offset+target.rate*pos.keyTime(k);
                        if (u<a0 || u>a1) continue;
                        path("Key "+k,"var q=A("+u+"),a=q[0],b=q[1],d="+size+";"+
                            "createPath([[a-d,b],[a,b-d],[a+d,b],[a,b+d]],[],[],true);");
                    }
                }
                paths++;
            }
        }
        if (!bounds && !handles && !anchors && !root.numProperties) return false;
        var ink=root.addProperty("ADBE Vector Graphic - Stroke");
        var palette=[[.32,.92,1],[1,.49,.68],[1,.83,.28],[.54,1,.63],[.76,.62,1]];
        ink.property("ADBE Vector Stroke Color").setValue(n?[1,.38,.26]:palette[layer.label%palette.length]);
        ink.property("ADBE Vector Stroke Width").setValue(stroke);
        return true;
    }
    app.beginUndoGroup("MR2 WIP Studio");
    try {
        folder=app.project.items.addFolder("MR2 WIP · "+src.name);
        items.push(folder);
        wip=comp("WIP · "+src.name,H);
        place(wip,src,start,H/2).locked=true;
        var drawn=0;
        for (i=targets.length-1;i>=0;i--) {
            var shape=wip.layers.addShape(),before=paths,issue="";
            try {
                if (!draw(targets[i],shape)) issue="표시할 이동 경로가 없습니다.";
            } catch(layerError) { issue="표시 생성 실패 · "+layerError.toString(); }
            if (issue) {
                shape.remove();
                paths=before;
                exclude(targets[i].name,issue);
            } else { drawn++; if (targets[i].space) spatialCount++; }
        }
        if (!drawn) throw Error("표시를 생성하지 못했습니다.");
        result=wip;
        if (split) {
            result=comp("COMPARE · "+src.name,H*2);
            place(result,src,start,H/2);
            place(result,wip,0,H*1.5);
        }
        // Start the preview on the source playhead if it is inside the work area.
        var cursor=(src.time>=start && src.time<end) ? src.time-start : 0;
        wip.time=cursor;
        if(split) result.time=cursor;
        result.openInViewer();
        return report("완료 · 레이어 "+drawn+"개 / 경로 "+paths+"개 / 제외 "+skipped+"개 / 3D 포함 "+spatialCount+"개");
    } catch(e) {
        for (i=items.length-1;i>=0;i--) try { items[i].remove(); } catch(ignore) {}
        return report("오류 · "+e.toString()+" (줄 "+e.line+")");
    } finally { app.endUndoGroup(); }
}
