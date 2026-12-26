#include <math.h>
#include <string.h>
/* solid voxel grid from triangles: sample densely */
void vox(int n,const float*T,const float*o,float r,int nx,int ny,int nz,unsigned char*g){
 for(int i=0;i<n;i++){const float*t=T+i*9;float e1[3],e2[3];double l1=0,l2=0,l3=0;for(int k=0;k<3;k++){e1[k]=t[3+k]-t[k];e2[k]=t[6+k]-t[k];l1+=e1[k]*e1[k];l2+=e2[k]*e2[k];double d=e2[k]-e1[k];l3+=d*d;}
  double L=sqrt(fmax(l1,fmax(l2,l3)));int m=(int)(L/(r*.45))+1;
  for(int a=0;a<=m;a++)for(int b=0;b<=m-a;b++){float u=(float)a/m,v=(float)b/m;float p[3];for(int k=0;k<3;k++)p[k]=t[k]+e1[k]*u+e2[k]*v;
   int x=(int)floorf((p[0]-o[0])/r),y=(int)floorf((p[1]-o[1])/r),z=(int)floorf((p[2]-o[2])/r);if(x<0||y<0||z<0||x>=nx||y>=ny||z>=nz)continue;g[((long)x*nz+z)*ny+y]=1;}
 }}
/* standing spans: for each column and each y where voxel solid and next (clear) voxels empty; radius check */
int stand(int nx,int ny,int nz,const unsigned char*g,int clear,int step,int rad,int maxl,short*out){
 int cnt=0;
 for(int x=0;x<nx;x++)for(int z=0;z<nz;z++){short*q=out+((long)x*nz+z)*maxl;int l=0;for(int i=0;i<maxl;i++)q[i]=-1;
  const unsigned char*c=g+((long)x*nz+z)*ny;
  for(int y=0;y<ny-clear-1&&l<maxl;y++){if(!c[y]||c[y+1])continue;
   int ok=1;for(int k=2;k<=clear;k++)if(c[y+k]){ok=0;break;}for(int dx=-rad;dx<=rad&&ok;dx++)for(int dz=-rad;dz<=rad&&ok;dz++){if(dx*dx+dz*dz>rad*rad+1)continue;int X=x+dx,Z=z+dz;if(X<0||Z<0||X>=nx||Z>=nz){ok=0;break;}
     const unsigned char*d=g+((long)X*nz+Z)*ny;for(int k=step+1;k<=clear;k++)if(d[y+k]){ok=0;break;}}
   if(ok){q[l++]=(short)y;cnt++;}}
 }return cnt;}
