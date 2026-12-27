const {ball,tube,arc,quilt,lathe,polar,add}=require('./model.cjs');
const {cos:C,sin:S,PI}=Math,t=2*PI;
function cushion(){
  const seam=a=>Math.pow(.5+.5*C(12*a),4);
  const top=(a,v)=>{
    let r=.006+.415*v-.009*seam(a)*v**5;
    let z=.114+.096*S(PI*(.03+.885*v))**.63-.021*seam(a)*(.82+.18*C(t*v))-.019*v;
    return polar(r,a,z);
  };
  lathe([0,0,0],[[0,0],[.32,0,'503530'],[.394,.024,'14424b'],[.427,.066,'1c7271'],[.43,.108,'1b8882'],[.411,.146,'147574'],[0,.124,'194d52']],72);
  quilt(top,'ffe2ae');
  // Nested folds, contrast welt and a button that pulls the seat down at its centre.
  for(let [r,h,w,m] of [[.42,.056,.012,'gold'],[.425,.109,.016,'e9a047'],[.419,.13,.012,'ffe4a4']])
    arc(u=>polar(r,t*u,h),w,m,96);
  for(let j=0;j<12;j++){
    let a=j*t/12;
    arc(u=>top(a,.06+.92*u),.005,'c49264');
    let p=polar(.424,a,.083);
    ball(p,.012,'gilt',1.47,1.4,a);
  }
  for(let j=0;j<6;j++){
    let a=(j+.5)*t/6;
    arc(u=>add(top(a+.193*S(t*u),.119+.432*S(PI*u)),[0,0,.003]),.007,'b87539');
  }
  ball([0,0,.14],.059,'gold',1,.48);
  ball([0,0,.158],.041,'teal',1,.51);
  for(let s of [-1,1]){
    const a=-PI/2+.79*s;
    ball(polar(.425,a,.087),.019,'red',2.1,1.2,a);
    tube([polar(.426,a,.078),polar(.474,a,.037),polar(.537,a,.015)],[.015,.018,.036],'bd382c');
    ball(polar(.476,a,.037),.021,'gold');
  }
}
module.exports={MeditationCushion:cushion};
