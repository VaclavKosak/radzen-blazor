const fs=require('fs');const d={};
for(const l of fs.readFileSync('time.csv','utf8').trim().split(/\r?\n/)){const p=l.split(',');const [v,g,s,n,m,x]=p;(d[[g,s,n].join('|')]??={})[m+v]??=[];d[[g,s,n].join('|')][m+v].push(+x)}
const med=a=>{a=[...a].sort((x,y)=>x-y);const h=a.length>>1;return a.length%2?a[h]:(a[h-1]+a[h])/2};
const out=[];
for(const k of Object.keys(d)){const [g,s,n]=k.split('|');const v=s.startsWith('Tree')?'tree':'chart';const a=d[k].msmaster,b=d[k]['ms'+v];
out.push({g,s,n:+n,a:med(a),a0:Math.min(...a),a1:Math.max(...a),b:med(b),b0:Math.min(...b),b1:Math.max(...b),ma:med(d[k].alloc_mbmaster),mb:med(d[k]['alloc_mb'+v]),k:a.length})}
fs.writeFileSync('agg.json',JSON.stringify(out));
for(const o of out)console.log(o.g.padEnd(9),o.s.padEnd(36),String(o.n).padStart(6),o.a.toFixed(2).padStart(10),`[${o.a0.toFixed(1)}-${o.a1.toFixed(1)}]`,o.b.toFixed(2).padStart(9),`[${o.b0.toFixed(1)}-${o.b1.toFixed(1)}]`,(o.a/o.b).toFixed(2)+'x','alloc',o.ma.toFixed(2),o.mb.toFixed(2),'k='+o.k)
