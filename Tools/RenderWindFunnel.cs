// Offline effect baker. From the mod root with the .NET 10 SDK:
// dotnet run -c Release --file Tools/RenderWindFunnel.cs -- Content/Textures/Yunjianzi/Yinxun/Twister.png
// For the steering button use: Content/Textures/Yunjianzi/UI/Abilities/GuideWind.png 256 1 icon
#:property PublishAot=false
using System;
using System.IO;
using System.IO.Compression;
using System.Numerics;
using System.Threading.Tasks;
using static System.MathF;

int tile = args.Length>1 ? int.Parse(args[1]) : 336;
int side = args.Length>2 ? int.Parse(args[2]) : 6;
int size = tile*side;
bool icon = args.Length>3 && args[3]=="icon";
var pixels = new byte[size*(1+4*size)];
Parallel.For(0,side*size, row =>
{
    int frame=row/tile, line=row%tile;
    float phase=Tau*frame/(side*side);
    int offset=(frame/side*tile+line)*(size*4+1)+1+frame%side*tile*4;
    float altitude=(1-(line+.5f)/tile)*2.96f-.26f;
    for(int i=0;i<tile;i++)
    {
        float x=((i+.5f)/tile-.5f)*2.96f;
        var rgba=Integrate(x,altitude,phase);
        if(icon)
        {
            float y=altitude-1.22f;
            float edge=1.48f-Max(Abs(x),Abs(y));
            float halo=Exp(-.92f*(x*x+y*y));
            var sky=new Vector3(.025f,.083f,.135f)+new Vector3(.075f,.29f,.32f)*halo;
            var jade=new Vector3(.58f,.9f,.82f);
            float star=Abs(Abs(x)-1.34f)+Abs(Abs(y)-1.34f);
            float rim=.63f*Ramp(.017f,.004f,Abs(edge-.078f))+.34f*Ramp(.024f,0,Abs(edge-.135f));
            sky=Vector3.Lerp(sky,jade,Max(rim,Ramp(.105f,.073f,star)));
            var rgb=new Vector3(rgba.X,rgba.Y,rgba.Z);
            rgba=new Vector4(Vector3.Lerp(sky,rgb*1.08f,Clamp(rgba.W*1.28f)),1);
        }
        int p=offset+4*i;
        pixels[p]=ToByte(rgba.X);pixels[p+1]=ToByte(rgba.Y);
        pixels[p+2]=ToByte(rgba.Z);pixels[p+3]=ToByte(rgba.W);
    }
});
WritePng(args[0],size,pixels);
Console.WriteLine($"Baked {side*side} frames at {tile}px");
static byte ToByte(float v)=>(byte)Math.Clamp((int)(v*255+.5f),0,255);
static float Clamp(float x)=>Math.Clamp(x,0,1);
static float Ease(float t)=>t*t*(3-2*t);
static float Ramp(float low,float high,float t)=>Ease(Clamp((t-low)/(high-low)));
static float Mix(float a,float b,float u)=>a+(b-a)*u;
static float Rand(uint seed)
{
    seed=(seed^(seed>>16))*0x7feb352du;
    seed=(seed^(seed>>15))*0x846ca68bu;
    return (seed^(seed>>16))*(2f/uint.MaxValue)-1;
}
static float Field(float x,float y,float z)
{
    float a=Floor(x),b=Floor(y),c=Floor(z);
    x=Ease(x-a);y=Ease(y-b);z=Ease(z-c);
    uint s=(uint)((int)a+193*(int)b+37633*(int)c);
    return Mix(Mix(Mix(Rand(s),Rand(s+1),x),Mix(Rand(s+193),Rand(s+194),x),y),
        Mix(Mix(Rand(s+37633),Rand(s+37634),x),Mix(Rand(s+37826),Rand(s+37827),x),y),z);
}

// Orthographic rays pitched toward the mouth. Sample density in the co-rotating,
// rising air column and integrate absorption front to back. The center is hollow.
static Vector4 Integrate(float screenX,float screenY,float phase)
{
    const float dz=.014f;
    float trans=1;
    Vector3 rgb=Vector3.Zero;
    for(float z=-1.38f;z<=1.38f && trans>.008f;z+=dz)
    {
        float h=(screenY-.327f*z)/2.08f;
        if(h<-.04f || h>1.088f)continue;
        float y=Clamp(h), y2=y*y;
        float radius=.101f+.30f*y+.248f*y2+.337f*y2*y2*y;
        if(Abs(screenX)>radius*1.46f+.27f || Abs(z)>radius*1.46f+.11f)continue;
        float x=screenX-.08f*y-.114f*Sin(5.6f*h-phase)*y-.055f*Sin(h*10+phase)*y;
        float d=z-.071f*y*Cos(phase-6*y);
        float r=Sqrt(x*x+d*d);
        float s=r/radius;
        if(s>1.52f || s<.1f)continue;

        float polar=Atan2(d,x)-phase;
        float a=polar+10.7f*h-1.4f*y2;
        float q=a+.22f*Sin(2*a+phase+3*h)+.11f*Sin(3*a+7*h-phase);
        float m=s*(1.82f+.9f*y);
        float u=Cos(q)*m,v=Sin(q)*m;
        float coarse=Field(u,v,4*h);
        float billow=Field(u*2.34f+coarse,v*2.34f+coarse,h*9f+coarse);
        float fleck=Field(5.54f*u+billow,5.54f*v+coarse,17*h);
        float phi=polar+4.2f*h+.18f*coarse;
        float b=Cos(phi)*(3.2f+2*y), c=Sin(phi)*(3.2f+2*y);
        float plume=Field(b+billow,c+coarse,h*18+.6f*Sin(2*polar+phase));
        float eddy=Field(b*2.5f+plume,c*2.5f+plume,h*34+fleck);
        float n=coarse+.55f*billow+.3f*fleck+.42f*plume+.24f*eddy;
        float ridge=.7f*Sin(3*q+5.3f*h+1.2f*n)+.43f*Sin(2*q+2*h+1.31f*n);
        float shear=Sin(6*a+4*h+2*n);
        float wall=.94f+.11f*n+.066f*ridge+.021f*shear+.04f*eddy;
        float lip=h-.028f*coarse-.013f*ridge-.014f*billow-.018f*plume;
        float top=1-Ramp(.969f,1.036f,lip);
        float edge=wall-s;
        float core=Ramp(.17f,.77f,s-.08f*n);
        float mist=Ramp(-.24f,.025f,edge);
        float opacity=Ramp(-.04f,.13f,h)*top;
        if(opacity<=0 || mist<=0)continue;
        float density=core*(.14f+1.3f*Ramp(-.028f,.19f,edge))+.058f+.42f*Ramp(.78f,.95f,h)*core;
        float threads=Ramp(.44f,.97f,ridge+.47f*n+.18f*shear);
        density*=.64f+.43f*threads+.26f*n+.11f*plume;
        float absorb=1-Exp(-Max(0,density)*mist*opacity*dz*(6.5f+2.1f/radius));

        float key=.462f-.102f*x/(r+.01f)-.185f*d/(r+.01f);
        float light=key+.15f*n+.19f*ridge+.078f*shear+.235f*threads+.03f*fleck+.063f*plume
            -.395f*(1-core)+.165f*Ramp(.8f,.99f,h);
        var color=Vector3.Lerp(new Vector3(.035f,.235f,.285f),new Vector3(.20f,.735f,.655f),Ramp(.08f,.69f,light));
        color=Vector3.Lerp(color,new Vector3(.995f,1f,.925f),Ramp(.57f,1.085f,light));
        rgb+=color*(trans*absorb);
        trans*=1-absorb;
    }
    float alpha=1-trans;
    return alpha<.0002f ? new Vector4(.29f,.74f,.68f,0) : new Vector4(rgb/alpha,alpha*Ramp(1.43f,1.22f,Abs(screenX))*Ramp(2.65f,2.53f,screenY));
}

// Straight-alpha RGBA, with no native graphics dependencies.
static void WritePng(string path,int size,byte[] rgba)
{
    using var dest=File.Create(path);
    dest.Write(new byte[]{137,80,78,71,13,10,26,10});
    byte[] Big(uint n)=>new[]{(byte)(n>>24),(byte)(n>>16),(byte)(n>>8),(byte)n};
    void Chunk(string tag,byte[] data)
    {
        dest.Write(Big((uint)data.Length));
        uint crc=uint.MaxValue;
        foreach(byte[] block in new[]{System.Text.Encoding.ASCII.GetBytes(tag),data})
        {
            dest.Write(block);
            foreach(byte b in block)
            {
                crc^=b;
                for(int k=0;k<8;k++)crc=(crc>>1)^((crc&1)!=0?0xedb88320u:0u);
            }
        }
        dest.Write(Big(~crc));
    }
    var header=new byte[13];
    Big((uint)size).CopyTo(header,0);Big((uint)size).CopyTo(header,4);
    header[8]=8;header[9]=6;
    Chunk("IHDR",header);
    using var bytes=new MemoryStream();
    using(var stream=new ZLibStream(bytes,CompressionLevel.Optimal,true))stream.Write(rgba);
    Chunk("IDAT",bytes.ToArray());
    Chunk("IEND",Array.Empty<byte>());
}
