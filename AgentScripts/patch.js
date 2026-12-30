const fs=require('fs');let src=fs.readFileSync('AgentScripts/patch.py','utf8').replace(/\r\n/g,'\n');src=src.slice(src.indexOf("S='Assets"));
const L=[];src=src.replace(/'''([\s\S]*?)'''|'((?:\\.|[^'\\\n])*)'/g,(m,a,b)=>{L.push(a!==undefined?a:b.replace(/\\n/g,'\n').replace(/\\'/g,"'"));return '$'+(L.length-1)+'$'});
src=src.replace(/\((\$\d+\$),\s*(\$\d+\$)\)/g,'[$1,$2]').replace(/\$(\d+)\$/g,'L[$1]').replace(/^S=/m,'const S=');
const out={};function sub(p,pairs){let s=fs.readFileSync(p,'utf8');const crlf=s.includes('\r\n');s=s.replace(/\r\n/g,'\n');for(const[a,b]of pairs){const n=s.split(a).length-1;if(n!==1)throw Error(p+' '+n+' '+a.slice(0,70));s=s.split(a).join(b)}out[p]=crlf?s.replace(/\n/g,'\r\n'):s}
eval(src);for(const p in out)fs.writeFileSync(p,out[p]);console.log(Object.keys(out).length,'files');
