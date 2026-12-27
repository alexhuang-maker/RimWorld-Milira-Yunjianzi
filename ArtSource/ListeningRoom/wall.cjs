// +Y toward the wall. Expose both sides of the ornaments and keep the wall
// clear behind them. The lower edge of each ledge rests on the wall face.
const {ball,tube,arc,box,lathe,polar,add,surface}=require('./model.cjs');
const {cos:C,sin:S,PI}=Math,t=2*PI;
function tassel(x,y,h,l){
  lathe([x,y,h-l],[[0,0],[.045,0,'red'],[.029,l*.72,'coral'],[.033,l*.8,'gold'],[.02,l*.88,'bronze'],[0,l,'red']],14);
  ball([x,y,h],.031,'red');
}
function pendant(){
  const z=.378;
  // A broad jade bi, inlaid on both faces. No backing plate or bracket.
  function circle(r,y,w,m){
    arc(u=>[r*C(t*u),y,z+1.13*r*S(t*u)],w,m,64);
  }
  circle(.239,0,.064,'teal');
  circle(.302,0,.014,'gold');
  circle(.178,0,.013,'gilt');
  for(let y of [-.061,.061]){
    circle(.271,y,.009,'gilt');circle(.202,y,.009,'gold');
    for(let a of [0,PI]){
      let p=[.237*C(a),y,z];
      ball(p,.056,'gold',.58,1.29);
      ball(add(p,[0,.022*Math.sign(y),0]),.036,'jade',.64,1.28);
    }
    for(let i of [1,3,5,7]){
      let a=i*PI/4;
      arc(u=>[.238*C(a+.28*u),y*1.17,z+.269*S(a+.28*u)],.009,'jade',10);
    }
  }
  arc(u=>[.055*S(t*u),0,.788+.092*C(t*u)],.015,'red');
  tube([[0,0,.736],[0,0,.456]],.012,'gold');
  ball([0,0,.721],.045,'gold');
  for(let j=0;j<5;j++){
    let a=j*t/5+PI/2;
    ball([.083*C(a),0,z+.091*S(a)],.051,'gilt',.65,1.12);
  }
  ball([0,0,z],.061,'coral',1.08,1.16);
  for(let x of [-.142,0,.142]){
    let b=x?.044:-.034;
    tube([[x,0,x?.123:.065],[x,x*.38,b]],.014,'red');
    ball([x,x*.29,b+.043],.037,'gold');
    tassel(x,x*.38,b,x?.114:.156);
  }
}
function lantern(){
  const p=[0,0,.004];
  arc(u=>[.05*S(t*u),0,.689+.098*C(t*u)],.011,'gold');
  lathe(p,[[0,0],[.065,.006,'gold'],[.103,.032,'teal'],[.115,.05,'gilt'],[.153,.121,'flame'],[.16,.293,'light'],[.15,.437,'light'],[.103,.514,'flame'],[.12,.533,'gold'],[.131,.554,'sea'],[.08,.583,'teal'],[.041,.592,'gold'],[0,.614,'gilt']],24);
  for(let j=0;j<6;j++){
    let a=(j+.5)*t/6;
    tube([[.114,.06],[.152,.121],[.161,.293],[.152,.437],[.103,.518]].map(([r,h])=>add(p,polar(r,a,h))),.006,'ce7526');
    let b=j*t/6;
    arc(u=>add(p,polar(.122-.04*u,b+.11*S(PI*u),.561+.028*u)),.006,'gold',8);
  }
  ball([0,0,.618],.036,'jade');
  ball([0,0,-.025],.03,'jade');
  tassel(0,0,-.066,.127);
}
function shelf(){
  box(0,0,-.051,.776,.32,.059,'sea',.023);
  box(0,0,.006,.802,.345,.029,'gold',.012);
  box(0,0,.032,.776,.32,.022,'teal');
}
function coral(){
  shelf();
  // Forked red branches and a little oyster with a pearl.
  function twig(path,r){
    let pts=path.map(([x,z,y=0])=>[x,y,z]);
    tube(pts,pts.map((_,i)=>r*(1-.55*i/(pts.length-1))),'e45640');
    ball(pts.at(-1),r*.49,'ff9963');
    for(let i=1;i<pts.length-1;i++)ball(pts[i],r*(1-.55*i/(pts.length-1)),'e45640');
  }
  twig([[-.104,.083],[-.143,.223],[-.105,.343],[-.14,.49,.009],[-.068,.62,.054],[-.079,.747,.082]],.049);
  twig([[-.12,.26],[-.243,.334],[-.289,.437],[-.26,.544]],.035);
  twig([[-.276,.407],[-.342,.469],[-.37,.528]],.027);
  twig([[-.137,.471],[-.194,.607],[-.183,.689]],.027);
  twig([[-.123,.358],[.015,.405],[.033,.514],[.117,.598],[.126,.674]],.033);
  twig([[.027,.49],[.023,.608]],.023);
  twig([[-.139,.218],[.011,.25],[.128,.375],[.163,.457]],.035);
  twig([[.126,.367],[.234,.404],[.261,.523]],.024);
  twig([[-.14,.49,.009],[-.066,.54,-.086],[-.039,.66,-.133]],.025);
  twig([[-.124,.34],[-.167,.348,.098],[-.196,.432,.144],[-.228,.493,.141]],.029);
  twig([[-.139,.218],[-.117,.26,-.101],[-.06,.379,-.128]],.026);
  ball([-.131,0,.087],.155,'c88b51',.71,.53);
  ball([-.199,-.061,.108],.076,'jade',.76,.65);
  for(let i=-3;i<=3;i++)ball([.22+.04*i,.038,.123+.035*C(i*.52)],.046,i%2?'pearl':'snow',1,2.5-.13*i*i);
  ball([.219,-.041,.155],.075,'gilt');
  ball([.218,-.046,.098],.138,'snow',.72,.35);
}
function peak(){
  shelf();
  function crag(x,y,r,h,m){
    lathe([x,y,.052],[[0,0],[r,0,'34494d'],[1.08*r,.29*h,m],[.79*r,.47*h,m],[.88*r,.71*h,m],[.32*r,.94*h,'aacabf'],[0,h,'e4e5d7']],6,.82,x*4);
  }
  crag(-.02,.03,.151,.701,'568488');
  crag(.136,-.026,.112,.455,'45646b');
  crag(-.158,-.049,.119,.345,'69908b');
  crag(.257,0,.081,.293,'92a098');
  tube([[-.261,0,.071],[-.23,0,.253],[-.292,0,.351],[-.263,0,.46]],[.034,.024,.021,.015],'iron');
  for(let [x,z] of [[-.266,.488],[-.327,.351],[-.179,.423]]){
    ball([x,0,z],.093,'407148',.95,.56);ball([x-.016,0,z+.027],.071,'87a94c',.8,.57);
  }
  for(let x of [-.266,.247,.157,-.173])ball([x,-.092,.081],.063,'pine',.75,.78);
}
module.exports={Pendant:pendant,Lamp:lantern,Peak:peak,Coral:coral};

// A jade hare and a cinnabar pestle. Profile faces the bowl. The raised ears
// are offset in depth so both remain legible on the end walls.
function hare(){
  shelf();
  const cream='fff0d8';
  ball([-.274,.009,.196],.079,'snow');
  ball([-.141,.009,.245],.151,cream,.78,1.29);
  for(let s of [-1,1]){
    ball([-.169,s*.065,.174],.102,'snow',.68,1.07);
    ball([-.081,s*.063,.113],.089,'snow',.67,.55);
    let a=[-.143,s*.048,.539],b=[s<0?-.258:-.143,s*.095,s<0?.833:.883];
    let at=k=>add(a,b.map((v,i)=>(v-a[i])*k));
    tube([at(0),at(.47),at(.81),b],[.026,.059,.051,.009],'snow');
    tube([at(.26),at(.55),at(.82)].map(p=>add(p,[.018,s*.042,0])),[.012,.033,.008],'ef9d91');
  }
  ball([-.087,0,.388],.121,'red',1.03,.27);
  ball([.022,-.034,.386],.035,'gold');
  ball([-.084,.006,.526],.15,cream,.94,.99);
  for(let s of [-1,1]){
    ball([-.003,.108*s,.558],.027,'4e2632',.74,1.27);
    ball([.004,.118*s,.57],.01,'snow');
    ball([-.032,.133*s,.498],.028,'pink',.39,.62);
    ball([.015,.052*s,.488],.063,'snow',1,.77);
  }
  ball([.075,0,.517],.021,'rose');
  let bowl=[.213,-.009,.057];
  lathe(bowl,[[0,0],[.088,0,'sea'],[.099,.039,'gold'],[.084,.061,'sea'],[.141,.145,'jade'],[.142,.187,'gold'],[.118,.19,'gilt'],[.096,.15,'teal'],[0,.13,'sea']]);
  tube([[.225,-.008,.242],[.171,-.008,.319],[.078,-.008,.548]],[.055,.033,.024],'b8492a');
  ball([.076,-.008,.545],.038,'gold');
  for(let s of [-1,1]){
    let p=[.117+.025*s,.027*s,.39-.044*s];
    tube([[-.085,s*.084,.312],[.044,s*.079,.308],p],[.049,.043,.04],'snow');
    ball(p,.048,'snow');
  }
}
function jingwei(){
  shelf();
  // A white bill carrying a single pale stone above a breaking wave.
  for(let [x,z,r] of [[-.17,.134,.136],[.002,.141,.155],[.188,.148,.115],[.314,.108,.06]]){
    ball([x,0,z],r,'258c99',.8,.65);
    arc(u=>[x+r*.86*C(PI*u),-.054,z+r*.57*S(PI*u)],.021,'91e2dc');
  }
  arc(u=>[.204+.102*C(PI*1.7*u),.009,.219+.112*S(PI*1.7*u)],.034,'59c2c0');
  ball([.186,-.002,.321],.037,'snow');
  for(let s of [-1,1]){
    tube([[-.065,s*.045,.407],[-.102,s*.055,.268],[-.039,s*.056,.252]],.018,'coral');
    tube([[-.098,s*.025,.4],[-.23,.052*s,.439],[-.391,s*.087,.539]],[.058,.055,.016],'203344');
  }
  ball([-.035,0,.428],.168,'273e4d',.64,.8);
  ball([.103,0,.548],.124,'263849',.85,1.04);
  for(let s of [-1,1]){
    ball([.145,s*.091,.582],.033,'gilt',.53,.94);ball([.15,s*.105,.589],.017,'dark');
    tube([[.113,s*.068,.636],[.053,s*.055,.681],[-.04,s*.038,.689]],[.026,.03,.007],'coral');
    for(let k=0;k<3;k++){
      let p=[-.274+k*.099,s*(.141+.018*k),.71+.052*k];
      tube([[.015,s*.059,.426],[-.127+k*.039,.117*s,.546],p],[.054,.063,.009],['115464','1d7582','49b9b4'][k]);
      ball([p[0]+.021,p[1],p[2]-.04],.015,'gilt',1,1.36);
    }
  }
  tube([[.18,0,.551],[.242,0,.532],[.331,0,.482]],[.058,.044,.009],'snow');
  ball([.312,0,.461],.048,'e0a26b',1,.78);
}
module.exports.Hare=hare;
module.exports.Jingwei=jingwei;

// Three curling yellow papers drying on a single lacquer rail.
function slips(){
  tube([[-.366,0,.641],[.366,0,.641]],.027,'iron');
  for(let x of [-.36,.36])ball([x,0,.641],.04,'gold');
  arc(k=>[.302*C(PI*k),0,.65+.158*S(PI*k)],.012,'red');
  ball([0,0,.812],.041,'jade');
  for(let s of [-1,0,1]){
    const sheet=(u,v)=>[s*(.214+.036*(1-v))+(u-.5)*.179-.026*S(6*v),
      -.036-.054*S(6*v+s*.65)+.019*C(PI*u),.622-(1-v)*(s?.66:.831)-.041*u*(1-v)];
    surface(sheet,(u,v)=>v<.04||v>.955||u<.085||u>.915?'c2792a':
      v<.085||v>.916?'red':s?'ffce60':'ffe59a',18,28);
    for(let sign of [-1,1]){
      function drawLine(pts,r=.01){
        tube(pts.map(([x,y])=>add(sheet(x,y),[0,.013*sign,0])),r,'b82b20');
      }
      drawLine([[.18,.8],[.49,.753],[.79,.815]]);
      if(s===0){
        drawLine([[.25,.674],[.74,.674],[.76,.481],[.26,.484],[.25,.674]]);
        drawLine([[.49,.86],[.51,.325],[.69,.391]]);
      } else {
        drawLine([[.17,.67],[.77,.67],[.33,.496],[.78,.55],[.42,.349],[.31,.402]]);
        drawLine([[.47,.859],[.56,.623],[.42,.45]]);
      }
      drawLine([[.32,.257],[.68,.257],[.68,.157],[.32,.157],[.32,.257]],.009);
    }
    ball([s*.214,0,.607],.041,'gold',1.86,1.42);
    if(!s)for(let q of [-1,1])ball([0,q*.071,.597],.027,'jade',1,1.15);
  }
}
// A hanging fly whisk with a bent wooden handle and a double-bellied gourd.
function gourd(){
  // Both cords go over the same pin.
  tube([[-.267,0,.683],[-.136,0,.799],[.124,0,.796]],.011,'red');
  ball([-.134,0,.795],.031,'gilt');
  const stem=[[-.274,.016,.731],[-.254,0,.644],[-.186,-.017,.53],[-.18,0,.37]];
  tube(stem,[.029,.024,.023,.032],'iron');
  ball(stem[0],.048,'jade');
  for(let z of [.34,.422])ball([-.18,0,z],.046,'gold',1,.57);
  surface((u,v)=>{const r=.029+.079*v+.009*S(9*t*u);
    return [-.18+.045*S(6*v)+r*C(t*u),r*S(t*u),.348-.486*v+.027*S(3*t*u)*v];
  },(u,v)=>v<.081?'teal':v<.12?'gold':v>.85?'dcb88a':'snow',54,24);
  arc(u=>[.133+.166*S(t*u),.025,.559+.238*C(t*u)],.015,'red');
  lathe([.121,0,-.087],[[0,0],[.113,.02,'bronze'],[.179,.103,'da731f'],[.185,.182,'ed9523'],
    [.158,.237,'ffb438'],[.069,.317,'d88717'],[.078,.345,'red'],[.131,.411,'eb881c'],
    [.122,.494,'ffb532'],[.055,.553,'ffbf4c'],[.051,.606,'bronze'],[.062,.63,'gold'],[0,.637,'iron']]);
  for(let s of [-1,1]){
    ball([.119,s*.185,.076],.064,'gold',.42,1.05);
    ball([.12,s*.205,.076],.041,'teal',.46,1.16);
    arc(u=>[.12+.176*S(PI*u),s*.063,.241+.067*S(t*u)],.018,'red');
  }
  tube([[.24,-.05,.205],[.308,-.077,.098],[.306,-.073,.073]],.013,'red');
  tassel(.306,-.073,.068,.146);
}
module.exports.Slips=slips;
module.exports.Gourd=gourd;
