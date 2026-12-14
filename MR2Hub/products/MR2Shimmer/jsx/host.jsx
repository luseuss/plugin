function mr2ShimmerApply(strength, bandWidth, duration, angle) {
    var comp = app.project ? app.project.activeItem : null;
    if (!(comp instanceof CompItem)) return "활성 컴포지션을 먼저 선택하세요.";

    strength = Math.max(10, Math.min(100, Number(strength) || 45));
    bandWidth = Math.max(20, Math.min(300, Number(bandWidth) || 90));
    duration = Math.max(0.3, Math.min(5, Number(duration) || 1.2));
    angle = Math.max(-60, Math.min(60, Number(angle) || 0));

    var start = comp.time;
    var end = Math.min(comp.duration, start + duration);
    if (end - start < comp.frameDuration * 2) return "현재 시간 뒤에 쉬머를 만들 프레임이 부족합니다.";
    duration = end - start;

    app.beginUndoGroup("MR2 Shimmer");
    try {
        var layer = comp.layers.addShape();
        layer.name = "MR2 Shimmer";
        layer.comment = "MR2_SHIMMER:0.1.0";
        layer.inPoint = start;
        layer.outPoint = end;
        layer.blendingMode = BlendingMode.ADD;
        layer.motionBlur = true;

        var root = layer.property("ADBE Root Vectors Group");
        var group = root.addProperty("ADBE Vector Group");
        group.name = "Soft light band";
        var vectors = group.property("ADBE Vectors Group");
        var rect = vectors.addProperty("ADBE Vector Shape - Rect");
        rect.property("ADBE Vector Rect Size").setValue([bandWidth, comp.height * 1.6]);
        rect.property("ADBE Vector Rect Roundness").setValue(bandWidth * 0.25);
        var fill = vectors.addProperty("ADBE Vector Graphic - Fill");
        fill.property("ADBE Vector Fill Color").setValue([1, 1, 1]);
        fill.property("ADBE Vector Fill Opacity").setValue(100);

        var transform = layer.property("ADBE Transform Group");
        transform.property("ADBE Rotate Z").setValue(angle);
        transform.property("ADBE Position").setValue([comp.width / 2, comp.height / 2]);
        var xStart = -comp.width;
        var xEnd = comp.width * 2;
        transform.property("ADBE Position").setValueAtTime(start, [xStart, comp.height / 2]);
        transform.property("ADBE Position").setValueAtTime(end, [xEnd, comp.height / 2]);

        var opacity = transform.property("ADBE Opacity");
        opacity.setValueAtTime(start, 0);
        opacity.setValueAtTime(start + duration * 0.5, strength);
        opacity.setValueAtTime(end, 0);

        for (var i = 1; i <= transform.property("ADBE Position").numKeys; i++) {
            transform.property("ADBE Position").setInterpolationTypeAtKey(i, KeyframeInterpolationType.LINEAR, KeyframeInterpolationType.LINEAR);
        }
        for (var j = 1; j <= opacity.numKeys; j++) {
            opacity.setInterpolationTypeAtKey(j, KeyframeInterpolationType.LINEAR, KeyframeInterpolationType.LINEAR);
        }
        layer.selected = true;
        return "MR2 Shimmer를 만들었습니다. 타임라인의 ‘MR2 Shimmer’ 레이어에서 결과를 확인하세요.";
    } catch (e) {
        return "쉬머 생성 오류: " + e.toString();
    } finally {
        app.endUndoGroup();
    }
}

function mr2ShimmerRemove() {
    var comp = app.project ? app.project.activeItem : null;
    if (!(comp instanceof CompItem)) return "활성 컴포지션을 먼저 선택하세요.";
    var count = 0;
    app.beginUndoGroup("Remove MR2 Shimmer");
    try {
        for (var i = comp.numLayers; i >= 1; i--) {
            var layer = comp.layer(i);
            if (layer.comment && layer.comment.indexOf("MR2_SHIMMER:") === 0) {
                layer.remove();
                count++;
            }
        }
        return count ? (count + "개의 MR2 Shimmer 레이어를 제거했습니다.") : "제거할 MR2 Shimmer 레이어가 없습니다.";
    } catch (e) {
        return "쉬머 제거 오류: " + e.toString();
    } finally {
        app.endUndoGroup();
    }
}
