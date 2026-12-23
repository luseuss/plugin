var MR2MotionPanel = (function () {
    function activeComp() {
        var item = app.project && app.project.activeItem;
        return item instanceof CompItem ? item : null;
    }

    function isTransform(property) {
        var name = property.matchName;
        return property.parentProperty &&
            property.parentProperty.matchName === "ADBE Transform Group" &&
            /^(ADBE (Position(_[012])?|Scale|Rotate [XYZ]))$/.test(name);
    }

    function restoreEase(change) {
        var property = change.property;
        var key = change.key;
        property.setInterpolationTypeAtKey(key, change.inType, change.outType);
        property.setTemporalEaseAtKey(key, change.inEase, change.outEase);
        if (change.bothBezier) {
            property.setTemporalContinuousAtKey(key, change.continuous);
            property.setTemporalAutoBezierAtKey(key, change.autoBezier);
        }
    }

    function edit(label, changes, apply, restore) {
        var i, restoreFailed = false;
        app.beginUndoGroup(label);
        try {
            for (i = 0; i < changes.length; i++) apply(changes[i]);
        } catch (error) {
            for (; i >= 0; i--) {
                try { restore(changes[i]); }
                catch (ignored) { restoreFailed = true; }
            }
            return "작업에 실패했습니다. " + error.message +
                (restoreFailed ? " AE의 실행 취소를 사용하세요." : " 이전 상태로 돌렸습니다.");
        } finally {
            app.endUndoGroup();
        }
        return null;
    }

    function ease(mode, influence) {
        var comp = activeComp();
        if (!comp) return "컴포지션을 열어 주세요.";
        if (!/^(both|in|out)$/.test(mode) || typeof influence !== "number" ||
                !isFinite(influence) || influence < 1 || influence > 100) {
            return "이징 방향과 강도(1–100%)를 확인하세요.";
        }

        var bezier = KeyframeInterpolationType.BEZIER;
        var hold = KeyframeInterpolationType.HOLD;
        var changes = [], skipped = 0;
        var layers = comp.selectedLayers;
        for (var i = 0; i < layers.length; i++) {
            var properties = layers[i].selectedProperties;
            for (var j = 0; j < properties.length; j++) {
                var property = properties[j];
                if (property.propertyType !== PropertyType.PROPERTY || !isTransform(property)) continue;
                var keys = property.selectedKeys;
                for (var k = 0; k < keys.length; k++) {
                    var key = keys[k];
                    var inType = property.keyInInterpolationType(key);
                    var outType = property.keyOutInterpolationType(key);
                    if (layers[i].locked || inType === hold || outType === hold ||
                            !property.isInterpolationTypeValid(bezier) ||
                            (property.isSpatial && property.keyRoving(key))) {
                        skipped++;
                        continue;
                    }
                    var bothBezier = inType === bezier && outType === bezier;
                    changes.push({
                        property: property, key: key, inType: inType, outType: outType,
                        inEase: property.keyInTemporalEase(key), outEase: property.keyOutTemporalEase(key),
                        bothBezier: bothBezier,
                        continuous: bothBezier && property.keyTemporalContinuous(key),
                        autoBezier: bothBezier && property.keyTemporalAutoBezier(key)
                    });
                }
            }
        }
        if (!changes.length) {
            return skipped ? "선택한 키가 잠겼거나 홀드·로빙 상태입니다." :
                "타임라인에서 위치, 스케일 또는 회전 키프레임을 선택하세요.";
        }

        function makeEase(current) {
            var result = [];
            for (var i = 0; i < current.length; i++) result.push(new KeyframeEase(0, influence));
            return result;
        }

        var failure = edit("MR2 Motion · 이징", changes, function (change) {
            var property = change.property, key = change.key;
            var inType = mode === "out" ? change.inType : bezier;
            var outType = mode === "in" ? change.outType : bezier;
            property.setInterpolationTypeAtKey(key, inType, outType);
            if (inType === bezier && outType === bezier) {
                property.setTemporalAutoBezierAtKey(key, false);
                property.setTemporalContinuousAtKey(key, false);
            }
            property.setTemporalEaseAtKey(key,
                mode === "out" ? change.inEase : makeEase(change.inEase),
                mode === "in" ? change.outEase : makeEase(change.outEase));
        }, restoreEase);
        return failure || changes.length + "개 키에 이징을 적용했습니다." +
            (skipped ? " 잠긴 키, 홀드 또는 로빙 키 " + skipped + "개를 건너뛰었습니다." : "");
    }

    function stagger(frames, reverse) {
        var comp = activeComp();
        if (!comp) return "컴포지션을 열어 주세요.";
        if (typeof frames !== "number" || !isFinite(frames) ||
                frames % 1 !== 0 || frames < 1 || frames > 300 ||
                typeof reverse !== "boolean") {
            return "시간차는 1–300 사이의 정수 프레임을 사용하세요.";
        }

        var layers = comp.selectedLayers;
        if (layers.length < 2) return "레이어를 두 개 이상 선택하세요.";
        layers.sort(function (a, b) { return reverse ? b.index - a.index : a.index - b.index; });
        var changes = [];
        for (var i = 1; i < layers.length; i++) {
            var layer = layers[i];
            var offset = i * frames * comp.frameDuration;
            if (layer.locked) return layer.name + " 레이어의 잠금을 해제하세요.";
            if (layer.outPoint + offset > comp.duration + 0.00001 ||
                    layer.startTime + offset > 10800) {
                return layer.name + " 레이어의 끝이 컴포지션을 벗어납니다. 시간차를 줄여 주세요.";
            }
            changes.push({ layer: layer, start: layer.startTime, offset: offset });
        }
        var failure = edit("MR2 Motion · 레이어 시간차", changes, function (change) {
            change.layer.startTime = change.start + change.offset;
        }, function (change) {
            change.layer.startTime = change.start;
        });
        return failure || changes.length + "개 레이어를 순서대로 늦췄습니다.";
    }

    return { ease: ease, stagger: stagger };
}());
