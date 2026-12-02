const fs=require('fs'),cp=require('child_process'),path=require('path');const B=path.resolve(__dirname,'..');
const F='Radzen.Blazor/FirstIndexMap.cs',C='Radzen.Blazor/CartesianSeries.cs',O='Radzen.Blazor/OrdinalScale.cs',I='Radzen.Blazor/RadzenTreeItem.razor.cs',T='Radzen.Blazor/RadzenTree.razor.cs';
const M=[['chart','control: no change',F,null],
['chart','duplicates: last index wins',F,['map.TryAdd(value, i);','map[value] = i;']],
['chart','null index lost',F,['return nullIndex;','return -1;']],
['chart','dictionary used for any IList type',F,['!comparerHashesReliably || (type != typeof(List<T>) && type != typeof(T[]) && type != typeof(ObservableCollection<T>))','!comparerHashesReliably']],
['chart','IEquatable without GetHashCode trusted',F,['readonly bool comparerHashesReliably = ComparerHashesReliably();','readonly bool comparerHashesReliably = true;']],
['chart','Equals without GetHashCode trusted',F,['if (!SelectionEquality.HashesReliably(valueType))','if (Environment.TickCount64 < 0)']],
['chart','stale count ignored',F,['ReferenceEquals(list, other) && count == other.Count','ReferenceEquals(list, other)']],
['chart','ItemIndex hit not verified',C,['index >= 0 && EqualityComparer<TItem>.Default.Equals(items[index], item)','index >= 0']],
['chart','ItemIndex miss not rechecked',C,['var current = items.IndexOf(item);','var current = index;']],
['chart','cache kept across parameter sets',C,['            itemIndexes = null;\n\n            if (Data != null','            if (Data != null']],
['chart','cache kept across Reload',C,['dataCache = null;\n            itemIndexes = null;','dataCache = null;']],
['chart','merge position off by one',O,['merged.Count < index &&','merged.Count <= index &&']],
['chart','merge trusts unreliable hashes',O,['if (!HashReliably(data) || !HashReliably(previous))','if (Environment.TickCount64 < 0)']],
['chart','merge drops tail',O,['            while (next < data.Count)\n            {\n                merged.Add(data[next++]);\n            }\n\n            return merged','            return merged']],
['chart','ordinal map not rebuilt for new Data',O,['indexes == null || !indexes.IsFor(categories)','indexes == null'],['dataIndexes = null;','']],
['tree','control: no change',I,null],
['tree','position hint not verified',I,[' || siblings[index] != this','']],
['tree','add without membership check',I,['if (item.siblingList == siblings)','if (Environment.TickCount64 < 0)']],
['tree','removal keeps membership',I,['item.siblingList = null;','']],
['tree','removal does not remove',I,['siblings.RemoveAt(index);','']],
['tree','focus check off by one',T,['CurrentItems[focusedIndex] == item','CurrentItems[Math.Max(0, focusedIndex - 1)] == item']],
];
const out=[];for(const [w,n,f,...rs] of M.filter(m=>/control|Equals without GetHashCode/.test(m[1]))){const wt=path.join(B,'mut-'+w),p=path.join(wt,f);const orig=fs.readFileSync(p,'utf8');let s=orig;let bad=false;
for(const r of rs)if(r){const a=r[0].replace(/\n/g,s.includes('\r\n')?'\r\n':'\n');if(!s.includes(a))bad=true;s=s.replace(a,()=>r[1].replace(/\n/g,'\r\n'))}
if(bad){console.log(w,n,'PATTERN NOT FOUND');continue}
fs.writeFileSync(p,s);const run=(flt)=>cp.spawnSync('dotnet',['test',path.join(wt,'Radzen.Blazor.Tests'),'-c','Release','-p:RestoreConfigFile='+path.join(B,'bench/nuget.config'),'--filter',flt],{encoding:'utf8',maxBuffer:1e8});
const r=run(w=='chart'?'FullyQualifiedName~ChartCategoryIndexTests':'FullyQualifiedName~TreePositionTests');const t=r.stdout;
const m=t.match(/Failed:\s+(\d+), Passed:\s+(\d+)/);const names=[...t.matchAll(/^\s+Failed\s+([\w.]+)/gm)].map(x=>x[1].split('.').pop());
const e=t.match(/error [A-Z]+\d+[^\n]*/);
console.log(w,'|',n,'|',m?`failed ${m[1]} passed ${m[2]}`:'BUILD '+(e&&e[0]),'|',names.join(','));fs.writeFileSync(p,orig)}
