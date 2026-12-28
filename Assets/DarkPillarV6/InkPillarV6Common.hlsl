// Dreamwalker / Ink Pillar v6: shared by the pillar body and its ink tongues.
// Ported line by line from the web page's GLSL (same numbers). Untested in Unity (written 2026-12-14).
// Pillar space: grows along local +Z from the object origin; cross-section in local X/Y.
#ifndef INK_PILLAR_V6_COMMON
#define INK_PILLAR_V6_COMMON
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

CBUFFER_START(UnityPerMaterial)
    float uTime;    // seconds (set by script)
    float uRoar;    // 0..1, rises fast on a roar and fades
    float uRoarT;   // seconds since the last roar
    float uRoarS;   // where along the pillar that roar's ink wave starts (metres)
    float uRate;    // average twist (radians per metre)
    float4 uPh;     // random phases of this pillar: twist x,y; breath z,w
    float uFront;   // growth front (metres from the root)
    float uLen;     // full length
    float uDone;    // 1 once it has reached the far wall
    float uR0;      // corner radius at the root (metres) = half the pillar thickness
    float4 _RimDir; // second light direction (world), xyz
    float4 _RimColor;
    float4 _Lick_ST;
CBUFFER_END

// GLSL mod: always the same sign as y (HLSL fmod is not)
float  gmod(float x, float y)   { return x - y * floor(x / y); }
float2 gmod(float2 x, float y)  { return x - y * floor(x / y); }


#ifndef PI
#define PI 3.14159265
#endif
#define R0 uR0
#define TAPER 0.09
#define MINF 0.5
#define TL 0.5
#define NX 6.0
#define SY 3.1
#define PS 2.2          // the brushwork is painted at 1/PS of the q scale (bigger strokes)
#define NXS (NX/PS)

float h12(float2 p){float3 p3=frac(float3(p.xyx)*.1031);p3+=dot(p3,p3.yzx+33.33);return frac((p3.x+p3.y)*p3.z);}
// value noise that wraps every `per` cells in x (so it goes round the pillar without a seam)
float vnP(float2 p,float per){
  float2 i=floor(p),f=frac(p);float2 u=f*f*(3.-2.*f);
  float x0=gmod(i.x,per),x1=gmod(i.x+1.,per);
  return lerp(lerp(h12(float2(x0,i.y)),h12(float2(x1,i.y)),u.x),lerp(h12(float2(x0,i.y+1.)),h12(float2(x1,i.y+1.)),u.x),u.y);}
float fbmP(float2 p,float per){float a=.5,s=0.;for(int i=0;i<4;i++){s+=a*vnP(p,per);p=p*2.+float2(0.,17.3);per*=2.;a*=.5;}return s;}

float taperAt(float s){return max(exp(-TAPER*max(s,0.)),MINF);}
// twist angle at s: the rate itself rises and falls along the pillar
float tw(float s){return uRate*(s-(cos(0.8*s+uPh.x)-cos(uPh.x))-0.15/2.3*(cos(2.3*s+uPh.y)-cos(uPh.y)));}
// breathing: a slow swell that runs along the pillar; its wavelength and speed drift all the time
float breath(float s,float t){
  float c1=0.21*t+uPh.z,c2=-0.13*t+uPh.w;
  float ph=3.0*s-(0.9/0.7)*cos(0.7*s+c1)-(0.45/1.9)*cos(1.9*s+c2)
          -(1.7*t-4.0*cos(0.17*t+uPh.z)-1.5*sin(0.29*t+1.0));
  float amp=0.055*(0.6+0.4*sin(0.5*s+0.11*t+uPh.w))+0.035*uRoar;
  float fix=smoothstep(0.,0.6,s)*lerp(1.,smoothstep(0.,0.6,uLen-s),uDone);
  return 1.+amp*sin(ph)*fix;}
// radius factor including the pointed head while growing
float shapeAt(float s,float t){
  float tip=uDone>0.5?1.:pow(clamp((uFront-s)/TL,0.,1.),0.7);
  return taperAt(s)*breath(s,t)*tip;}

// ---- where the ink has spread: slow drifting stains, plus a wave that runs out from each roar ----
float spread(float2 q,float s,float t){
  float m=fbmP(float2(q.x*0.5,q.y*0.3-t*0.05),NX*0.5);
  m+=0.18*sin(q.y*0.45-t*0.21+3.*vnP(float2(q.x*0.5,q.y*0.2),NX*0.5));
  float d=abs(s-uRoarS)-1.5*uRoarT;
  m+=0.55*exp(-d*d/0.06)*exp(-uRoarT/2.2);
  return smoothstep(0.42,0.72,m);}

// ---- Starry-Night brush streams that wind into spirals here and there ----
// rotate the pattern round c; the turn dies out completely by 1.7*rad, so nearby cells never leave a seam
float2 twirlP(float2 q,float2 c,float rad,float a){
  float2 d=q-c;d.x=gmod(d.x+NXS*0.5,NXS)-NXS*0.5;
  float r=length(d)/(1.7*rad);
  float k=a*pow(max(1.-r*r,0.),3.);float cs=cos(k),sn=sin(k);
  return c+float2(cs*d.x-sn*d.y,sn*d.x+cs*d.y);}
float2 warp(float2 q,float t){
  // three spiral cells round the pillar, one every 3 units along; some have a small counter-curl beside them
  float2 G=float2(NXS/3.,3.4/PS);
  float2 cell=floor(q/G);
  for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++){
    float2 c=cell+float2(float(i),float(j));
    float cx=gmod(c.x,3.);
    float2 r=float2(h12(float2(cx,c.y)+11.1),h12(float2(cx,c.y)+37.7));
    float on=step(0.45,h12(float2(cx,c.y)+5.3));
    float sg=h12(float2(cx,c.y)+71.)>0.5?1.:-1.;
    float2 ctr=(c+0.3+0.4*r)*G;
    float rad=(0.62+0.3*r.y)/PS;
    float a=sg*(5.5+1.5*r.x)*(0.8+0.2*sin(t*(0.3+0.2*r.y)+r.x*6.));
    q=twirlP(q,ctr,rad,a*on);
    q=twirlP(q,ctr+float2(0.7*sg,1.0)/PS,0.32/PS,-sg*4.*on*step(0.5,r.y));
  }
  return q;}
// brush streams: bands that follow the flow; each band keeps one paint tone that drifts slowly along it,
// so a stroke never breaks into blocks. Returns brightness 0..1.
// Each band of paint flows along the pillar at its own pace, surging and easing on its own clock.
// bandDisp = how far band k has flowed by time t; bandVel = its speed now (always forward).
float bandSk(float k){return 0.35+1.3*h12(float2(k,5.3));}
float bandWk(float k){return 0.3+0.4*h12(float2(k,6.1));}
float bandDisp(float k,float t){float w=bandWk(k);return 0.17*bandSk(k)*(t+0.8/w*sin(w*t+6.283*h12(float2(k,7.7))));}
float bandVel(float k,float t){float w=bandWk(k);return bandSk(k)*(1.+0.8*cos(w*t+6.283*h12(float2(k,7.7))));}
float meander(float y){return (0.22*sin(y*PS*0.8+uPh.x)+0.1*sin(y*PS*2.1+2.))/PS;}
// brush streams: bands that follow the flow; each band keeps one paint tone that drifts slowly along it,
// so a stroke never breaks into blocks. Returns brightness 0..1 (a faint dark relief; green comes from shear).
float strokes(float2 q,float t){
  float NB=20.;float bw=NXS/NB;
  float b=(q.x+meander(q.y-0.17*t))/bw;float k=gmod(floor(b),NB);float f=frac(b);
  float y=(q.y-bandDisp(k,t))*PS;
  float bh=h12(float2(k,3.1));
  float lvl=bh<0.5?0.15:(bh<0.8?0.5:0.9);
  float drift=vnP(float2(k*3.7,y*0.35),1e4)-0.5;
  float tone=clamp(lvl+0.55*drift,0.,1.);
  float rip=vnP(float2(k*2.3,y*1.7-t*(0.4+0.6*h12(float2(k,9.7)))),1e4);
  tone*=0.4+0.8*rip*rip;
  float w=0.74+0.3*(vnP(float2(k*5.1,y*1.3),1e4)-0.5);
  float body=smoothstep(w+0.12,w-0.12,abs(f-0.5)*2.);
  float bris=0.86+0.14*sin(f*23.+4.*vnP(float2(k,y*4.),1e4));
  return lerp(0.02,tone*bris,body);}
// speed difference across the nearest band seam: x = |speed here - speed of the neighbour across the seam|, y = distance to that seam (band widths)
float2 seamDv(float2 q,float t){
  float NB=20.;float bw=NXS/NB;
  float b=(q.x+meander(q.y-0.17*t))/bw;float k=gmod(floor(b),NB);float f=frac(b);
  float kn=gmod(k+(f<0.5?-1.:1.),NB);
  return float2(abs(bandVel(k,t)-bandVel(kn,t)),min(f,1.-f));}
// smooth version for the tongues: speed differences of the nearby seams, blended by distance, so it never jumps
float seamDvSmooth(float2 q,float t){
  float NB=20.;float bw=NXS/NB;
  float b=(q.x+meander(q.y-0.17*t))/bw;float k0=floor(b);float acc=0.,wt=0.;
  for(int j=-1;j<=2;j++){float sj=k0+float(j);float w=pow(max(1.-abs(b-sj)/1.6,0.),2.);
    acc+=w*abs(bandVel(gmod(sj-1.,NB),t)-bandVel(gmod(sj,NB),t));wt+=w;}
  return acc/max(wt,1e-4);}
// a thin hairline right on the seam, lit only when the two streams either side move at very different speeds
float bandShear(float2 q,float t){
  float2 sd=seamDv(q,t);
  float line=1.-smoothstep(0.018,0.05,sd.y);
  return smoothstep(1.0,2.0,sd.x)*line;}
// shear round each spiral: the ring part way out turns against its surroundings, more so while the spiral tightens or loosens.
float swirlShear(float2 q,float t){
  float2 G=float2(NXS/3.,3.4/PS);float2 cell=floor(q/G);float sw=0.;
  for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++){
    float2 c=cell+float2(float(i),float(j));float cx=gmod(c.x,3.);
    float2 r=float2(h12(float2(cx,c.y)+11.1),h12(float2(cx,c.y)+37.7));
    float on=step(0.45,h12(float2(cx,c.y)+5.3));
    float2 ctr=(c+0.3+0.4*r)*G;float rad=(0.62+0.3*r.y)/PS;
    float2 d=q-ctr;d.x=gmod(d.x+NXS*0.5,NXS)-NXS*0.5;
    float rr=length(d)/(1.7*rad);float x=max(1.-rr*rr,0.);
    float wv=0.3+0.2*r.y;
    float rate=(5.5+1.5*r.x)*0.2*wv*abs(cos(t*wv+r.x*6.));
    sw+=on*smoothstep(0.38,0.55,rr)*smoothstep(0.85,0.6,rr)*(0.15+rate);}
  return smoothstep(0.3,0.9,sw);}

#endif
