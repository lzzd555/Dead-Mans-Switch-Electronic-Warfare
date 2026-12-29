// EW authorization stations. Run with Node and @resvg/resvg-js 2.6.2.
// DMS consoles occupy 128 px of a 256 px canvas. The interaction cell
// follows the keyboard. Side and rear faces use separate projections.
const fs = require('node:fs')
const path = require('node:path')
const { Resvg } = require('@resvg/resvg-js')
const out = path.resolve(__dirname, '../../Textures/Things/Building/EWVault')
const top = '#939c98', front = '#535e59', panel = '#757f7b', inset = '#3e4845'
const bezel = '#555c58', black = '#212524', keys = '#6b716e', dark = '#343a38'
const edge = '#090a09', brass = '#937545'
const rect = (x,y,w,h,c) => '<rect x="'+x+'" y="'+y+'" width="'+w+'" height="'+h+'" fill="'+c+'"/>'
const poly = (pts,c) => '<polygon points="'+pts+'" fill="'+c+'"/>'
const repeat = (a,fn) => a.map(fn).join('')
const translate = (x,y,s) => '<g transform="translate('+x+' '+y+')">'+s+'</g>'
const rotate = (x,y,s) => '<g transform="translate('+x+' '+y+') rotate(90)">'+s+'</g>'
const shell = pts => '<polygon points="'+pts+'" fill="'+top+'" stroke="#000" stroke-width="12" stroke-linejoin="round"/>'
const hatch = repeat([0,1,2,3],i=>translate(i*30,0,poly('0,10 10,0 27,0 17,10',brass)))
const vents = repeat([0,1,2,3,4],i=>rect(i*10,0,6,12,'#626d69'))
const keyboard = rect(0,0,78,27,bezel) + rect(4,4,70,19,dark)
  + repeat([0,1,2,3,4,5],i=>rect(7+11*i,6,8,6,keys))
  + repeat([7,18,53,64],x=>rect(x,15,8,6,keys)) + rect(29,15,21,6,keys)

function station(signed) {
  const light = signed ? '#84c09a' : '#e7b35b'
  const text = signed ? '#638e74' : '#b48b51'
  // Three segments join into a single strip once the signature is registered.
  const lamp = rect(0,0,76,19,black) + (signed ? rect(5,4,66,11,light) :
    repeat([5,28,51],x=>rect(x,4,20,11,light)))
  const reader = rect(0,0,32,64,inset)+rect(5,5,22,54,bezel) +
    rect(10,8,7,33,black) + rect(10,47,11,7,light)
  const display = rect(0,0,78,48,bezel)+rect(4,4,70,40,black)
    + rect(10,10,17,27,text) + rect(13,15,10,6,black)
    + rect(34,11,32,4,text)+rect(34,19,25,4,text)
    + rect(34,31,signed?32:12,5,light)
  const pedestal = rect(64,188,128,36,front) + rect(64,215,128,9,dark)
    + translate(65,214,hatch)
  const south = shell('64,40 192,40 192,224 64,224') + pedestal
    + rect(64,40,128,47,top)+rect(64,87,128,103,panel)
    + translate(71,49,lamp)+translate(71,80,display)
    + translate(71,134,keyboard) + translate(154,97,reader)
    + translate(155,51,repeat([0,7,14],y=>rect(0,y,29,4,inset)))
    + rect(64,170,128,20,front) + rect(77,177,68,6,dark)+rect(163,177,17,6,light)
    + rect(75,197,85,7,inset)
  const north = shell('64,64 192,64 192,224 64,224') + pedestal
    + rect(64,64,128,49,panel) + translate(106,69,keyboard)
    + rect(71,69,26,27,inset)+rect(76,75,16,5,black)+rect(76,84,8,5,light)
    + rect(106,100,78,9,black)+rect(115,102,signed?58:25,4,text)
    + rect(64,113,128,53,top)+translate(89,126,lamp)
    + rect(64,166,128,49,front) + rect(71,173,114,34,inset)
    + translate(78,181,vents)+rect(151,182,23,5,panel)+rect(151,192,15,5,panel)
  const side = shell('64,26 113,26 151,64 192,64 192,224 64,224')
    + rect(64,26,49,128,top)+rect(64,154,128,70,front)
    + poly('113,26 151,64 151,190 113,154',inset)
    + rect(151,64,41,126,panel)
    + rotate(181,104,keyboard)
    + rect(155,70,28,27,inset)+rect(161,75,16,5,black)+rect(161,85,10,6,light)
    + poly('117,69 147,99 147,178 117,150',black)
    + poly('122,84 130,92 130,118 122,110',text)
    + poly('134,96 137,99 137,131 134,128',text)
    + poly('140,102 143,105 143,128 140,125',text)
    + poly('122,131 142,150 142,157 122,138',signed?light:text)
    + rotate(99,63,lamp)+rotate(98,34,repeat([0,7,14],x=>rect(x,0,4,24,inset)))
    + rect(73,165,27,35,inset)+rect(80,174,13,6,panel)+rect(80,184,13,6,panel)
    + rect(64,214,128,10,dark)+translate(65,214,hatch)
  return {north, south, east:side, west:'<g transform="translate(256 0) scale(-1 1)">'+side+'</g>'}
}

fs.mkdirSync(out,{recursive:true})
for (const name of ['Authorization','Signed']) {
  for (const [dir,body] of Object.entries(station(name==='Signed'))) {
    const svg = '<svg xmlns="http://www.w3.org/2000/svg" width="256" height="256">'+body+'</svg>'
    fs.writeFileSync(path.join(out,name+'_'+dir+'.png'),new Resvg(svg).render().asPng())
  }
}
