import {readFileSync,writeFileSync,mkdirSync} from "node:fs";
const root=new URL("../products/MR2WipStudio/",import.meta.url);
const dist=new URL("../../dist/",import.meta.url);
mkdirSync(dist,{recursive:true});
const read=p=>readFileSync(new URL(p,root),"utf8");
writeFileSync(new URL("MR2-WIP-Studio-0.1.3.jsx",dist),'\ufeff#target aftereffects\n#targetengine "MR2WipStudio"\n'+read("jsx/host.jsx")+"\n"+read("panel.jsx"));
