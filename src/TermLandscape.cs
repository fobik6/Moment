using System;
using System.Windows;
using System.Windows.Media;
namespace Moment {
 // One landscape per term. The backdrop is static, foreground elements move independently.
 internal sealed class TermLandscape {
  readonly int id,season;
  readonly bool night;
  readonly DrawingGroup terrain=new DrawingGroup();
  readonly Brush ink,leaf,gold,white,rose,glow,water,sky;
  readonly Pen twig,shine,rain;
  readonly Geometry blade=Shape("M0 0 Q-10 -17 2 -38 Q10 -16 0 0Z");
  readonly Geometry petal=Shape("M0 0 Q-16 -9 0 -31 Q14 -10 0 0Z");
  readonly Geometry bolt=Shape("M0 0 L-31 47 -13 43 -56 116 -26 59 -44 65 Z M-28 53 L-70 68 -84 93 -68 72 Z");
  static Geometry Shape(string path){var g=Geometry.Parse(path);g.Freeze();return g;}
  static Color C(string s){return (Color)ColorConverter.ConvertFromString("#"+s);}
  static Brush B(string s){var b=new SolidColorBrush(C(s));b.Freeze();return b;}
  static Pen P(Brush b,double w){var p=new Pen(b,w){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};p.Freeze();return p;}
  static double S(double t){return Math.Sin(t);}
  static double F(double n){return n-Math.Floor(n);}
  static Point Pt(double x,double y){return new Point(x,y);}
  static void Place(DrawingContext d,double x,double y,double a,double sx,double sy){
   var m=Matrix.Identity;m.Scale(sx,sy);m.Rotate(a);m.Translate(x,y);d.PushTransform(new MatrixTransform(m));
  }
  internal TermLandscape(int term,bool light){
   id=term;season=SolarDates.Season(id);
   night=!light||id==12||id==4||id==18;
   string[] tones={"739AC0","567BAB","93C9BE","87B7C3","536783","83BEBE","8AB7A4","7CB2B2","68C2AA","9DC594","D6B769","66C5DB","213F62","E7A76B","DAB774","98B8BE","91B5C5","E39363","354E73","AF9199","92A3BC","86AFCD","719BC4","DE997C"};
   string top=light?tones[id]:"192942",horizon=night?"536D88":new[]{"FFF1DC","F8F5D3","FFE5C2","EFF7FF"}[season];
   sky=new LinearGradientBrush(C(top),C(horizon),90);
   water=new LinearGradientBrush(C(horizon),C(night?"253D56":tones[id]),90);
   ink=B(night?"182F49":new[]{"365E5F","255861","72483A","35536D"}[season]);
   leaf=B(new[]{"718D50","307E69","B75929","7DA3C3"}[season]);
   white=B("FFF9E9");gold=B(id==23?"FF9764":"FFCB67");rose=B(id==0||id==1?"C9314D":"EF869D");
   glow=new RadialGradientBrush(C("DDFFF4A9"),C("00FFD979"));
   twig=P(ink,3);shine=P(white,1.4);rain=P(B("B8D8E9"),1.1);
   using(var d=terrain.Open()){
    var random=new Random(420+season);
    for(int k=0;k<4;k++){
     var path=new StreamGeometry();
     using(var g=path.Open()){
      g.BeginFigure(Pt(-10,330),true,true);
      double noise=0;
      for(int x=-10;x<=915;x+=3){
       noise=noise*.85+(random.NextDouble()-.5)*6;
       double y=222+k*25+S(x*.013+k*2)*23+S(x*.036+k)*9+noise;
       y+=(1-Math.Abs(x-450)/450)*41;
       g.LineTo(Pt(x,Math.Min(326,y)),true,false);
      }
      g.LineTo(Pt(915,330),true,false);
     }
     d.PushOpacity(.18+k*.115);
     d.DrawGeometry(new LinearGradientBrush(((SolidColorBrush)ink).Color,C(horizon),90),null,path);d.Pop();
    }
    d.DrawRectangle(water,null,new Rect(0,329,900,171));
    for(int i=0;i<110;i++){
     double x=random.NextDouble()*900,y=331+random.NextDouble()*152;
     d.PushOpacity(.24);d.DrawLine(shine,Pt(x,y),Pt(x+4+random.NextDouble()*30,y));d.Pop();
    }
    // Distant wooded promontory and pavilion.
    d.PushOpacity(.62);
    d.DrawGeometry(ink,null,Shape("M900 296 Q855 300 828 314 Q798 309 760 326 L650 344 900 344Z"));
    for(int i=0;i<34;i++){
     double x=800+random.NextDouble()*100,y=321-(x-800)*.21;
     double r=5+random.NextDouble()*15;
     d.DrawEllipse(ink,null,Pt(x,y-r*.38),r,r*.72);
    }
    Place(d,759,324,0,.84,.84);
    d.DrawGeometry(ink,null,Shape("M-32 -18 Q-11 -20 0 -38 Q11 -20 32 -18 Q0 -11 -32 -18 Z M-23 -13 H23 V-10 H-23 Z M-27 0 H27 V5 H-27Z"));
    for(int n=-18;n<=18;n+=12)d.DrawLine(twig,Pt(n,-16),Pt(n,1));
    d.Pop();d.Pop();
   }
   terrain.Freeze();
  }
  internal void Draw(DrawingContext d,double w,double h,double t,bool preview){
   if(w<=0||h<=0)return;
   Place(d,0,0,0,w/900,h/500);
   if(!preview)d.PushOpacity(.31);
   if(preview)d.DrawRectangle(sky,null,new Rect(0,0,900,500));
   double sunY=id==23?225-36*S(t*.3):id==11?129:166;
   double xSun=id==23?254:681;
   bool wet=id==3||id==4||id==7||id==22;
   if(!wet){
    double r=id==11||id==23||id==18?38:23;
    d.PushOpacity(.65+.12*S(t));d.DrawEllipse(glow,null,Pt(xSun,sunY),r*3,r*3);d.Pop();
    d.DrawEllipse(night||id==11?white:gold,null,Pt(xSun,sunY),r,r);
    if(id==11)for(int j=0;j<16;j++){
     Place(d,xSun,sunY,j*22.5+t*3,1,1);d.PushOpacity(.55);d.DrawLine(shine,Pt(0,-47),Pt(0,-62-6*S(t+j)));d.Pop();d.Pop();
    }
   }
   if(id==4){
    double flash=Math.Pow(Math.Max(0,S(t*1.23+.9)),24);
    d.PushOpacity(.06+flash*.82);Place(d,634,85,0,1.5,1.36);d.DrawGeometry(white,null,bolt);d.Pop();d.Pop();
   }
   d.PushOpacity(preview?1:.46);d.DrawDrawing(terrain);d.Pop();
   for(int i=0;i<21;i++){
    double x=xSun+42*S(4*i+t*.4),y=335+i*3.8+S(t+i)*2;
    d.PushOpacity(wet?.08:.42);d.DrawLine(night?shine:Pale,Pt(x,y),Pt(x+8+18*F(i*.31),y));d.Pop();
   }
   if(id==20||id==15||id==13||id==6){
    for(int j=0;j<7;j++){
     double x=1100*F(.27*j+t*(id==15?.033:.014))-100;
     double y=240+14*j+9*S(t*.55+j);
     d.PushOpacity(id==20?.6:.32);
     d.DrawEllipse(mist,null,Pt(x,y),210,id==13?10:33);d.Pop();
    }
   }
   if(wet&&id!=22){
    for(int j=0;j<(id==7?30:83);j++){
     double x=900*F(j*.618-t*.074),y=500*F(j*.373+.21*S(j*24.17)+t*.66);
     d.PushOpacity(.52);d.DrawLine(id==4?shine:rain,Pt(x,y),Pt(x-4,y+18));d.Pop();
    }
    for(int j=0;j<15;j++){
     double u=F(j*.61+t*.58),r=2+u*(id==7?42:18);
     d.PushOpacity(.83*(1-u));d.DrawEllipse(null,shine,Pt(900*F(j*.39),342+62*F(j*.73)),r,r*.22);d.Pop();
    }
   }
   if(id==2||id==5||id==6){
    for(int j=0;j<16;j++){
     double x=900*F(.618*j+t*.037),y=420*F(j*.37+t*.055)+10*S(j+t);
     Place(d,x,y,70*j+t*46,.32,.38);d.DrawGeometry(id==2?rose:white,null,petal);d.Pop();
    }
   }
   if(id==9||id==10||id==16||id==18||id==19||id==0||id==1){
    for(int j=0;j<24;j++){
     double u=F(j*.618+t*(id==10?.42:.23)),x=900*F(.373*j),y=338+62*F(.717*j);
     d.PushOpacity(.78*Math.Sin(u*Math.PI));
     if(id==9||id==16||id==18){
      double r=(id==9?35:15)*u;
      d.DrawEllipse(null,shine,Pt(x,y),r,r*.25);
      if(id!=9&&u<.3)d.DrawEllipse(white,null,Pt(x,y-45*(1-u/.3)),2,3);
     }else{
      double r=3+12*Math.Sin(u*Math.PI);
      d.DrawLine(id==10?Pale:shine,Pt(x-r,y),Pt(x+r,y));
      d.DrawLine(shine,Pt(x,y-r*.42),Pt(x,y+r*.42));
     }
     d.Pop();
    }
   }

   if(id==12){
    for(int j=0;j<35;j++){
     double x=900*F(j*.618)+21*S(t+j),y=305+55*S(j*1.7+t*.5);
     d.PushOpacity(.55+.44*S(t*2+j));d.DrawEllipse(glow,null,Pt(x,y),12,12);d.DrawEllipse(white,null,Pt(x,y),2,2);d.Pop();
    }
   }
   if(id==8||id==14||id==17||id==15||id==19){
    for(int j=0;j<15;j++){
     double x=900*F(.618*j+t*(id==14?.12:.048)),y=100+260*F(.37*j+.06*t)+16*S(t+j);
     Place(d,x,y,70*j+t*54,.85,.6);d.DrawGeometry(j%3==0&&id!=8?gold:leaf,null,blade);d.Pop();
    }
   }
   if(id==21||id==22||id==0||id==1){
    for(int j=0;j<(id==22?155:id==21?49:22);j++){
     double r=1+F(j*.57)*(id==22?4:1.8);
     d.PushOpacity(.72);d.DrawEllipse(white,null,Pt(900*F(j*.618+S(j*8.23)*.32)+14*S(t+j),500*F(j*.491+S(j*71.3)*.37+t*.028*r)),r,r);d.Pop();
    }
   }
   if(!preview)d.Pop();
   d.Pop();
  }
  static readonly Pen Pale=P(B("FFE1A3"),1.6);
  readonly Brush mist=new RadialGradientBrush(C("E8FFFFFF"),C("00FFFFFF"));
 }
}