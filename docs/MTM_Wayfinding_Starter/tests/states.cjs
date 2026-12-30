const fs=require('node:fs'),assert=require('node:assert/strict'),vm=require('node:vm')
const src=fs.readFileSync(__dirname+'/../mockups/index.html','utf8').split('<script>')[1].split('</script>')[0]
let ctx=vm.createContext({document:{getElementById:()=>({})},canvas:{firstChild:{setAttribute(){}}},panel:{},query:{value:''},edit:{}})
function run(s){vm.runInContext(s,ctx);return ctx.panel.innerHTML}
function frame(n){if(process.argv[2])fs.writeFileSync(process.argv[2]+'/'+n+'.svg',ctx.canvas.innerHTML)}
run(src);assert.match(run("query.value='rack';draw()"),/2 results/);frame('search')
assert.match(run("choose('a12')"),/Aisle 14/);frame('detail')
assert.match(run('take()'),/Where are you/);frame('check')
assert.match(run("check('d','Manual')"),/100 m/);frame('route')
assert.match(ctx.panel.innerHTML,/Turn left toward north/)
run("go('editor');closed=true;draw()");frame('editor')
assert.match(run("clearAll();choose('a12');take()"),/140 m/)
run("check('d','GPS')");frame('gps')
run("check('b','Beacon')");frame('ble')
assert.match(run("clearAll();query.value='nonsense';draw()"),/0 results/)
assert.match(run("query.value='erp-a12';draw()"),/1 results/)
console.log('Prototype state checks passed')
