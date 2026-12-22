#target aftereffects
#include "../products/MR2WipStudio/jsx/host.jsx"
// Run only in an empty project. No project is saved. Remove only the temporary test items.
(function(){
    var report=[],project=app.project,owned=[];
    function log(s){report.push(s);$.writeln(s);}
    function check(ok,msg){if(!ok)throw Error(msg);}
    function near(a,b,msg){check(Math.abs(a-b)<.05,msg+" "+a+" vs "+b);}
    function tr(l,key){return l.property("ADBE Transform Group").property("ADBE "+key);}
    function test(){
        check(project && !project.numItems,"SKIP: use an empty project");
        var src=project.items.addComp("MR2 alignment test",640,360,1,6,25);
        owned.push(src);
        var parent=src.layers.addNull(6);
        owned.push(parent.source);
        tr(parent,"Anchor Point").setValue([0,0]);
        tr(parent,"Position").setValue([320,180]);
        tr(parent,"Rotate Z").setValueAtTime(2,0);
        tr(parent,"Rotate Z").setValueAtTime(3,90);
        var child=src.layers.addSolid([1,.4,.2],"Child",100,50,1,6);
        owned.push(child.source);
        child.parent=parent;
        tr(child,"Anchor Point").setValue([50,25]);
        tr(child,"Position").setValue([80,0]);
        tr(child,"Rotate Z").setValue(0);
        src.workAreaStart=2;src.workAreaDuration=3;src.time=3;
        src.openInViewer();
        parent.selected=false;child.selected=true;
        var msg=mr2Wip(true,true,true,true,false,1.5,85,12,true);
        log(msg);
        var compare=project.activeItem;
        check(compare && compare.height===720,"Expected compare");
        var wip=compare.layer(1).source;
        owned.unshift(compare,wip,compare.parentFolder);
        near(compare.time,1,"compare playhead");near(wip.time,1,"wip playhead");
        near(compare.layer(2).startTime,-2,"upper timing");
        near(wip.layer(2).startTime,-2,"lower timing");
        var shapes=wip.layer(1).property("ADBE Root Vectors Group");
        function point(n,t,index){
            var p=shapes.property(n).property("ADBE Vector Shape");
            var pts=p.valueAtTime(t,false).vertices;
            check(!p.expressionError,p.expressionError);return pts[index];
        }
        function verify(t,x,y,ax,ay){
            var corner=point(1,t,0),handle=point(2,t,0),anchor=point(10,t,2);
            near(corner[0],x,"bounds x");near(corner[1],y,"bounds y");
            near(handle[0]+6,x,"handle x");near(handle[1]+6,y,"handle y");
            near(anchor[0],ax,"anchor x");near(anchor[1],ay,"anchor y");
        }
        verify(0,350,155,400,180);verify(1,345,210,320,260);verify(74/25,345,210,320,260);
        log("PASS AE parent rotation, shape coordinates and comparison timing");
        var scene=project.items.addComp("MR2 camera test",640,360,1,6,25);
        owned.push(scene);
        var card=scene.layers.addSolid([.1,.6,.8],"Depth card",100,50,1,6);
        owned.push(card.source);
        card.threeDLayer=true;
        tr(card,"Anchor Point").setValue([50,25,0]);
        tr(card,"Position").setValueAtTime(2,[400,180,0]);
        tr(card,"Position").setValueAtTime(3,[400,180,500]);
        var camera=scene.layers.addCamera("MR2 test camera",[320,180]);
        tr(camera,"Position").setValue([320,180,-500]);
        camera.property("ADBE Camera Options Group").property("ADBE Camera Zoom").setValue(500);
        scene.workAreaStart=2;scene.workAreaDuration=3;scene.time=3;
        scene.openInViewer();camera.selected=false;card.selected=true;
        log(mr2Wip(false,true,true,true,true,1.5,85,12,true,false,false,true,true));
        var depth=project.activeItem;
        check(depth && depth!==scene && depth.name.indexOf("WIP")===0,"3D generation");
        owned.unshift(depth,depth.parentFolder);
        shapes=depth.layer(1).property("ADBE Root Vectors Group");
        verify(0,350,155,400,180);
        verify(1,335,167.5,360,180);
        verify(74/25,335,167.5,360,180);
        log("PASS AE 3D camera, Z animation and fixed-size handles");
    }
    if(!project||project.numItems){log("SKIP: nonempty or missing project");return;}
    app.beginUndoGroup("MR2 WIP isolated verification");
    try{test();}catch(e){log("FAIL "+e.toString()+" at "+e.line);}
    finally{
        for(var i=0;i<owned.length;i++)try{owned[i].remove();}catch(ignore){}
        app.endUndoGroup();
    }
    var file=new File(File($.fileName).parent.parent.parent.fsName+"/dist/wip-ae-013-test.txt");
    if(file.open("w")){file.write(report.join("\n"));file.close();}
})();
