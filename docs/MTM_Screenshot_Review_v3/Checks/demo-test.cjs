const fs=require('fs'),assert=require('assert'),vm=require('vm'),path=require('path')
const html=fs.readFileSync(path.join(__dirname,'../index.html'),'utf8')
class Element{
 constructor(){this.children=[]}
 setAttribute(k,v){this[k]=v}
 append(e){this.children.push(e)}
 replaceChildren(...v){this.children=v}
 close(){this.open=false}
 showModal(){this.open=true}
}
const nodes={};for(const m of html.matchAll(/id="(\w+)"/g))nodes[m[1]]=new Element()
nodes.flag.type=nodes.keep.type='checkbox'
vm.runInNewContext(html.split('<script>')[1].split('</script>')[0],{document:{getElementById:k=>nodes[k],createElement:()=>new Element()},Image:Element})
assert.equal(nodes.canvas.children[0].src,'Design/example.png')
nodes.alt.value='';nodes.alt.oninput();assert(nodes.count.textContent.includes('issues: 1'))
nodes.close.onclick();assert(nodes.promptBox.open);nodes.discard.onclick();assert(nodes.alt.value)
nodes.next.onclick();assert(nodes.canvas.textContent.includes('No annotated'))
nodes.original.onclick();assert(nodes.canvas.textContent.includes('excludes'))
nodes.prev.onclick();assert(nodes.mode.textContent.includes('Annotated'))
nodes.flag.checked=true;nodes.flag.oninput();nodes.close.onclick();nodes.confirm.onclick()
assert(nodes.status.textContent.includes('saved'));assert(!nodes.promptBox.open)
console.log('Demo state tests passed using a minimal DOM stub.')
