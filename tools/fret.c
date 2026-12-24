// Headliner fretbar: SDF path tracer. Rays run from the game's camera through a flat card on the board.
// usage: bar W H spp mode state out   mode 0=studio 1=lens light (lane id in state2) 2=strip light
#include <math.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <pthread.h>
typedef struct{float x,y,z;}V;
static inline V v(float a,float b,float c){V r={a,b,c};return r;}
static inline V add(V a,V b){return v(a.x+b.x,a.y+b.y,a.z+b.z);} static inline V sub(V a,V b){return v(a.x-b.x,a.y-b.y,a.z-b.z);}
static inline V mul(V a,float s){return v(a.x*s,a.y*s,a.z*s);} static inline V had(V a,V b){return v(a.x*b.x,a.y*b.y,a.z*b.z);}
static inline float dot(V a,V b){return a.x*b.x+a.y*b.y+a.z*b.z;} static inline V norm(V a){return mul(a,1/sqrtf(dot(a,a)));}
static inline float mx(float a,float b){return a>b?a:b;} static inline float mn(float a,float b){return a<b?a:b;} static inline float cl(float x,float a,float b){return x<a?a:x>b?b:x;}
static inline float smax(float a,float b,float k){float h=mx(k-fabsf(a-b),0)/k;return mx(a,b)+h*h*k*.25f;}
static inline float ss(float a,float b,float x){x=cl((x-a)/(b-a),0,1);return x*x*(3-2*x);}

// One Stage Tour fret, in fret-local units, seen from the game's camera through a flat card at y=YP.
// out: float N (neutral light) , M (lane-colored light), A (coverage) per pixel
static int W,H,SPP,SLOT; static float RISE; static float *img,*alb,*nrm;
#define EXT .82f
#define YP .034f
#define SC .95f
enum{M_GROUND,M_METAL,M_RING,M_CAP,M_WELL};
static inline float edge(float x,float z){float a=fabsf(x)-.16f,b=fabsf(z)-.11f,ax=mx(a,0),bz=mx(b,0);return sqrtf(ax*ax+bz*bz)+mn(mx(a,b),0)-.24f;}
static float map(V p,int*m){
  float d=edge(p.x,p.z), best=p.y; int mm=M_GROUND;
  if(d>.20f||p.y>.42f){ if(m)*m=mm; return mn(best,mx(d-.13f,p.y-.36f)>0?mx(d-.13f,p.y-.36f):best); }
  // machined frame: flat top land, long outer bevel, small inner chamfer
  float o=d-.114f,i=.040f-d,t=p.y-.052f; float fr=smax(smax(o,i,.004f),t,.006f); fr=smax(fr,(o+t*1.35f+.030f)*.595f,.010f); fr=smax(fr,(i+t+.007f)*.7071f,.003f);
  { float g=fabsf(d-.066f)-.0022f; fr=smax(fr,-mx(g,.0475f-p.y),.0015f); }                       // one fine turned groove
  if(fr<best){best=fr;mm=M_METAL;}
  // lit gasket seated inside the frame
  float rg=sqrtf((d-.0290f)*(d-.0290f)+(p.y-.031f)*(p.y-.031f))-.0090f; rg=mn(rg,mx(mx(d-.038f,.010f-d),p.y-.030f)); if(rg<best){best=rg;mm=M_RING;}
  float we=mx(d-.040f,p.y-.004f); if(we<best){best=we;mm=M_WELL;}
  // molded cap: drafted side wall, soft shoulder, shallow crown
  float top=.104f+RISE, qx=p.x/.43f, qz=p.z/.37f, crown=.036f-.040f*qx*qx*qx*qx-.052f*qz*qz; float side=d-(-.001f-.05f*(p.y-top+.03f)); float up=(p.y-(top+crown-.030f))*.90f;
  float cap=smax(side,up,.062f); cap=mx(cap,-p.y); cap*=.92f; if(cap<best){best=cap;mm=M_CAP;}
  if(m)*m=mm; return best;}
static V grad(V p){ const float e=.0006f; float a=map(v(p.x+e,p.y-e,p.z-e),0),b=map(v(p.x-e,p.y-e,p.z+e),0),c=map(v(p.x-e,p.y+e,p.z-e),0),d=map(v(p.x+e,p.y+e,p.z+e),0); return norm(v(a-b-c+d,-a-b+c+d,-a+b-c+d));}
static int hit(V o,V d,float*t,int*m){ float s=*t; for(int i=0;i<150;i++){ V p=add(o,mul(d,s)); if(p.y>.43f&&d.y>0)return 0; float h=map(p,m); if(h<.0002f){*t=s;return 1;} s+=h*.85f; if(s>40)return 0;} *t=s;return 1;}
static inline unsigned rn(unsigned*s){*s^=*s<<13;*s^=*s>>17;*s^=*s<<5;return*s;} static inline float rf(unsigned*s){return (rn(s)>>8)*(1.f/16777216.f);}
static float hash(int a,int b){unsigned h=a*374761393u+b*668265263u;h=(h^(h>>13))*1274126177u;return ((h^(h>>16))&0xffffff)/16777216.f;}
static float noise(float x,float y){int i=floorf(x),j=floorf(y);float f=x-i,g=y-j;f=f*f*(3-2*f);g=g*g*(3-2*g);
  return (hash(i,j)*(1-f)+hash(i+1,j)*f)*(1-g)+(hash(i,j+1)*(1-f)+hash(i+1,j+1)*f)*g;}

static float bx(float a,float c,float w,float s){return ss(w+s,w,fabsf(a-c));}
// A stage at night: a long overhead bank, a row of small lamps on the back truss, two side fills, a dim room.
static float env(V d0){ V d=d0; d.x+=SLOT*.085f; float el=asinf(cl(d0.y,-1,1));
  float c=.022f+.030f*cl(d0.y,0,1); 
  c+=.06f*bx(el,.46f,.12f,.16f)*(d.z>0); c+=5.0f*bx(el,.205f,.034f,.012f)*bx(d.x,0,.215f,.022f)*(d.z>0);
  { float a=d.x/mx(.05f,d.z+.35f*0+fabsf(d.y)*.0f+.001f); (void)a; }
  if(d.z>-.2f){ float y=d0.y; float row=bx(y,.850f,.040f,.014f)*bx(d.x,0,.36f,.04f); c+=3.6f*row; }              // overhead bank
  for(int k=-3;k<=3;k++){ float q=(d.x-k*.150f)*(d.x-k*.150f)+(d0.y-.730f)*(d0.y-.730f)*1.6f; if(d.z>0) c+=2.6f*ss(.030f*.030f*1.9f,.030f*.030f*.7f,q); } // truss lamps
  c+=1.5f*bx(d.x,-.86f,.08f,.10f)*ss(.02f,.2f,d0.y)+1.5f*bx(d.x,.86f,.08f,.10f)*ss(.02f,.2f,d0.y);
  if(d.z<0) c+=.9f*ss(.80f,.92f,d0.y)*ss(-.60f,-.30f,d.z);
  c+=4.2f*ss(.86f,.95f,d.x*.10f+d0.y*.95f+d.z*.30f);                                                      // front wash
  return c;}
static void basis(V n,V*a,V*b){*a=norm(fabsf(n.x)>.7f?v(-n.y,n.x,0):v(0,-n.z,n.y));*b=v(n.y*a->z-n.z*a->y,n.z*a->x-n.x*a->z,n.x*a->y-n.y*a->x);}
static V cosd(V n,unsigned*s){float u=rf(s),p=6.2831853f*rf(s),r=sqrtf(u);V a,b;basis(n,&a,&b);return norm(add(add(mul(a,r*cosf(p)),mul(b,r*sinf(p))),mul(n,sqrtf(1-u))));}
static V ggx(V n,float al,unsigned*s){float u=rf(s),p=6.2831853f*rf(s),c=sqrtf((1-u)/(1+(al*al-1)*u)),q=sqrtf(1-c*c);V a,b;basis(n,&a,&b);return norm(add(add(mul(a,q*cosf(p)),mul(b,q*sinf(p))),mul(n,c)));}

static void trace(V o,V d,unsigned*s,float*N,float*M,float*al,V*ab,V*nn){
  float thr=1; int tint=0; float t0=0;
  for(int b=0;b<6;b++){ float t=b?.0012f:0; if(!b)t=mx(0,(.42f-o.y)/d.y); int m;
    if(!hit(o,d,&t,&m)){ float L=thr*env(d); if(tint)*M+=L; else *N+=L; return; }
    V p=add(o,mul(d,t)),n=grad(p); if(dot(n,d)>0)n=mul(n,-1);
    if(m==M_GROUND){ n=v(0,1,0); if(!b){ V w=cosd(n,s); float tt=.002f; int mm; int h=hit(v(p.x,.0012f,p.z),w,&tt,&mm)&&mm!=M_GROUND; *al=h?1:0; *nn=n; return; }
      thr*=.03f; o=add(p,mul(n,.001f)); d=cosd(n,s); continue; }
    if(!b){*al=1;*nn=n;}
    float F0,dif=0,ro; int metal=0; float ang=atan2f(p.z,p.x);
    if(m==M_METAL){ metal=1; float dd=edge(p.x,p.z); float br=noise(dd*640+SLOT*31+p.y*500,ang*4+SLOT*7)*.6f+noise(dd*1500+p.y*900,ang*13)*.4f, sm=noise(p.x*9+SLOT*5,p.z*9);
      F0=.135f*(.80f+.40f*br); ro=.20f+.13f*br+.07f*sm; n=norm(add(n,mul(v(p.x-cl(p.x,-.16f,.16f),0,p.z-cl(p.z,-.11f,.11f)),(br-.5f)*.22f))); }
    else if(m==M_RING){ F0=.045f; dif=.55f; ro=.22f; float e=.80f; if(tint||1)*M+=thr*e; if(!b){} }
    else if(m==M_CAP){ F0=.048f; dif=.64f; float gr=noise(p.x*260,p.z*260+p.y*260)-.5f,gq=noise(p.x*23+SLOT*3,p.z*23)-.5f; ro=.105f+.05f*(gq+.5f); n=norm(add(n,v(gr*.010f+gq*.008f,0,(noise(p.z*260+9,p.x*260)-.5f)*.010f))); }
    else { F0=.02f; dif=.03f; ro=.5f; }
    if(!b)*ab=v(metal?F0:dif,metal?F0:dif,metal?F0:dif);
    V h=ggx(n,ro*ro,s); float hd=-dot(d,h); if(hd<=0){h=n;hd=mx(0,-dot(d,n));} float F=F0+(1-F0)*powf(1-hd,5)*(metal?.7f:.9f);
    float pr=metal?1:cl(F*2.2f,.18f,.85f); V nd;
    if(rf(s)<pr){ nd=add(d,mul(h,2*hd)); if(dot(nd,n)<=.001f)return; thr*=F/pr; }
    else{ nd=cosd(n,s); thr*=dif*(1-F)/(1-pr); if(m==M_CAP||m==M_RING)tint=1; }
    o=add(p,mul(n,.0010f)); d=norm(nd); if(b>1&&thr<.02f)return; } }
static int next=0; static pthread_mutex_t mu=PTHREAD_MUTEX_INITIALIZER;
static void*work(void*u){ V cam=v(-SLOT/SC,5.075f/SC,(-11.58f)/SC+.02f); for(;;){ pthread_mutex_lock(&mu);int j=next++;pthread_mutex_unlock(&mu); if(j>=H)return 0;
  for(int i=0;i<W;i++){ unsigned s=(j*7919u+i*104729u+13u)*2654435761u|1u; rn(&s);rn(&s); float N=0,M=0,al=0; V A=v(0,0,0),G=v(0,0,0);
    for(int k=0;k<SPP;k++){ V q=v(((i+rf(&s))/W*2-1)*EXT,YP,((j+rf(&s))/H*2-1)*EXT); V d=norm(sub(q,cam)); float a=0,n0=0,m0=0; V ab=v(0,0,0),nn=v(0,0,0); trace(cam,d,&s,&n0,&m0,&a,&ab,&nn); N+=mn(n0,10);M+=mn(m0,10);al+=a;A=add(A,ab);G=add(G,nn);}
    float*o=img+4*(j*W+i),*a=alb+3*(j*W+i),*n=nrm+3*(j*W+i); float r=1.f/SPP; o[0]=N*r;o[1]=M*r;o[2]=0;o[3]=al*r; a[0]=A.x*r;a[1]=A.y*r;a[2]=A.z*r;n[0]=G.x*r;n[1]=G.y*r;n[2]=G.z*r; } } }
int main(int c,char**a){ W=atoi(a[1]);H=atoi(a[2]);SPP=atoi(a[3]);SLOT=atoi(a[4]);RISE=atof(a[5]);
  img=malloc(16l*W*H);alb=malloc(12l*W*H);nrm=malloc(12l*W*H); pthread_t t[2]; for(int i=0;i<2;i++)pthread_create(t+i,0,work,0); for(int i=0;i<2;i++)pthread_join(t[i],0);
  FILE*f=fopen(a[6],"wb"); fwrite(img,16,W*H,f);fwrite(alb,12,W*H,f);fwrite(nrm,12,W*H,f);fclose(f);return 0;}
