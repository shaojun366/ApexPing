using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;

namespace ApexPing
{
    internal sealed class PetSprite
    {
        public readonly BitmapSource Image;
        public readonly byte[] Alpha;
        public readonly bool SourceFacesRight;
        public readonly Point SourceMouth;
        public int Width { get { return Image.PixelWidth; } }
        public int Height { get { return Image.PixelHeight; } }
        PetSprite(BitmapSource image,byte[] alpha,bool facesRight,Point mouth) {
            Image=image; Alpha=alpha; SourceFacesRight=facesRight; SourceMouth=mouth;
        }
        static bool CompletePng(Stream input) {
            // WIC can return a partially decoded image for a truncated PNG. Require its closing IEND chunk.
            if(input.Length<45) return false;
            byte[] signature={137,80,78,71,13,10,26,10},ending={0,0,0,0,73,69,78,68,174,66,96,130};
            foreach(byte expected in signature) if(input.ReadByte()!=expected) return false;
            input.Seek(-ending.Length,SeekOrigin.End);
            foreach(byte expected in ending) if(input.ReadByte()!=expected) return false;
            input.Position=0; return true;
        }
        internal static PetSprite Load(string path,string skinId) {
            try {
                if(!File.Exists(path) || new FileInfo(path).Length>20*1024*1024) return null;
                BitmapSource source;
                using(var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)) {
                    if(!CompletePng(input)) return null;
                    var decoder=BitmapDecoder.Create(input,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                    if(decoder.Frames.Count!=1) return null;
                    source=decoder.Frames[0];
                    if(source.PixelWidth<16 || source.PixelHeight<16 || source.PixelWidth>4096 || source.PixelHeight>4096) return null;
                    source=new FormatConvertedBitmap(source,PixelFormats.Bgra32,null,0); source.Freeze();
                }
                int width=source.PixelWidth,height=source.PixelHeight,stride=width*4;
                var pixels=new byte[stride*height]; source.CopyPixels(pixels,stride,0);
                int left=width,top=height,right=-1,bottom=-1;
                for(int y=0;y<height;y++) for(int x=0;x<width;x++) {
                    if(pixels[y*stride+x*4+3]<12) continue;
                    left=Math.Min(left,x); top=Math.Min(top,y); right=Math.Max(right,x); bottom=Math.Max(bottom,y);
                }
                if(right<left || bottom<top) return null;
                // Crop only the decoded display image; keep the packaged PNG unchanged.
                left=Math.Max(0,left-2); top=Math.Max(0,top-2);
                right=Math.Min(width-1,right+2); bottom=Math.Min(height-1,bottom+2);
                int cropWidth=right-left+1,cropHeight=bottom-top+1;
                var image=new CroppedBitmap(source,new Int32Rect(left,top,cropWidth,cropHeight)); image.Freeze();
                var alpha=new byte[cropWidth*cropHeight];
                for(int y=0;y<cropHeight;y++) for(int x=0;x<cropWidth;x++) alpha[y*cropWidth+x]=pixels[(y+top)*stride+(x+left)*4+3];
                bool facesRight=skinId=="starcape" || skinId=="samurai";
                // Interaction anchors measured on the original square PNGs, then transformed with the crop.
                Point sourceMouth=skinId=="starcape" ? new Point(.805,.225) : skinId=="samurai" ? new Point(.758,.323) : skinId=="jester" ? new Point(.337,.255) : new Point(.28,.285);
                Point mouth=new Point((width*sourceMouth.X-left)/cropWidth,(height*sourceMouth.Y-top)/cropHeight);
                return new PetSprite(image,alpha,facesRight,mouth);
            } catch(Exception ex) {
                if(ex is IOException || ex is FileFormatException || ex is UnauthorizedAccessException || ex is NotSupportedException || ex is ArgumentException || ex is System.Runtime.InteropServices.COMException) return null;
                throw;
            }
        }
        public bool OpaqueAt(int x,int y) { return x>=0 && y>=0 && x<Width && y<Height && Alpha[y*Width+x]>=32; }
    }

    internal static class PetSprites
    {
        static readonly Dictionary<string,PetSprite> cache=new Dictionary<string,PetSprite>(StringComparer.Ordinal);
        public static PetSprite Get(string id) {
            id=PetSkins.Ids[PetSkins.IndexOf(id)];
            PetSprite sprite;
            if(cache.TryGetValue(id,out sprite)) return sprite;
            foreach(string folder in new [] { Path.Combine("pet-assets","stickers"),Path.Combine("pets","stickers") }) {
                sprite=PetSprite.Load(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,folder,id+".png"),id);
                if(sprite!=null) { cache[id]=sprite; return sprite; }
            }
            // Do not cache a missing asset, so installing the optional local artwork can recover in-process.
            return null;
        }
    }

    internal sealed class NessieSticker : Grid
    {
        PetSprite sprite;
        PetRig2D rig;
        MeshGeometry3D mesh;
        readonly Viewport3D viewport=new Viewport3D { Width=240,Height=250,ClipToBounds=false };
        readonly GeometryModel3D model=new GeometryModel3D();
        string skinId="classic";
        public bool FacingRight { get; private set; }
        public bool HasImage { get { return sprite!=null; } }
        public string SkinId {
            get { return skinId; }
            set {
                string next=PetSkins.Ids[PetSkins.IndexOf(value)];
                if(next==skinId && sprite!=null) return;
                skinId=next; sprite=PetSprites.Get(next);
                FacingRight=sprite!=null && sprite.SourceFacesRight; BuildMesh();
            }
        }
        public NessieSticker() {
            Width=240; Height=250;
            viewport.Camera=new OrthographicCamera(new Point3D(120,125,1000),new Vector3D(0,0,-1),new Vector3D(0,1,0),240);
            var scene=new Model3DGroup(); scene.Children.Add(new AmbientLight(Colors.White)); scene.Children.Add(model);
            viewport.Children.Add(new ModelVisual3D { Content=scene }); Children.Add(viewport);
            RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.HighQuality); SkinId="classic";
        }
        void BuildMesh() {
            if(sprite==null) { rig=null; mesh=null; model.Geometry=null; return; }
            Rect area=ImageBounds;
            rig=new PetRig2D(skinId,sprite.SourceFacesRight,area.Width,area.Height);
            var uv=new PointCollection(); var indices=new Int32Collection();
            for(int row=0;row<=PetRig2D.Rows;row++) for(int col=0;col<=PetRig2D.Columns;col++) uv.Add(new Point((double)col/PetRig2D.Columns,(double)row/PetRig2D.Rows));
            for(int row=0;row<PetRig2D.Rows;row++) for(int col=0;col<PetRig2D.Columns;col++) {
                int index=row*(PetRig2D.Columns+1)+col;
                indices.Add(index); indices.Add(index+PetRig2D.Columns+1); indices.Add(index+1);
                indices.Add(index+PetRig2D.Columns+2); indices.Add(index+1); indices.Add(index+PetRig2D.Columns+1);
            }
            uv.Freeze(); indices.Freeze(); mesh=new MeshGeometry3D { TextureCoordinates=uv,TriangleIndices=indices };
            var texture=new ImageBrush(sprite.Image) { Stretch=Stretch.Fill,ViewportUnits=BrushMappingMode.RelativeToBoundingBox,TileMode=TileMode.None };
            // Emissive-only WPF meshes keep zero surface alpha on a transparent host:
            // they look correct in the opaque settings card but disappear on the desktop.
            // White ambient lighting preserves the PNG colors and diffuse material carries its alpha.
            texture.Freeze(); var material=new DiffuseMaterial(texture); material.Freeze();
            model.Geometry=mesh; model.Material=material; model.BackMaterial=material;
            ApplyVertices();
        }
        void ApplyVertices() {
            if(rig==null || mesh==null) return;
            Rect area=ImageBounds; var vertices=new Point3DCollection(rig.Vertices.Length);
            foreach(PetRigPoint point in rig.Vertices) {
                double x=area.X+point.X; if(Mirrored) x=240-x;
                vertices.Add(new Point3D(x,250-area.Y-point.Y,0));
            }
            vertices.Freeze(); mesh.Positions=vertices;
        }
        public void Pose(double now,string state,double reactionAge) {
            if(rig==null) return;
            rig.Update(now,state,reactionAge); ApplyVertices();
        }
        Rect ImageBounds {
            get {
                if(sprite==null) return Rect.Empty;
                double scale=Math.Min(210.0/sprite.Width,184.0/sprite.Height);
                double width=sprite.Width*scale,height=sprite.Height*scale;
                return new Rect(120-width/2,227-height,width,height);
            }
        }
        bool Mirrored { get { return sprite!=null && FacingRight!=sprite.SourceFacesRight; } }
        public Point Mouth {
            get {
                if(sprite==null) return new Point(65,95);
                Rect area=ImageBounds;
                PetRigPoint mouth=rig.MapTexture(sprite.SourceMouth.X,sprite.SourceMouth.Y);
                double x=area.X+mouth.X;
                return new Point(Mirrored ? 240-x : x,area.Y+mouth.Y);
            }
        }
        public void Face(double facing) {
            bool direction=FacingRight;
            if(facing>15) direction=true; else if(facing < -15) direction=false;
            if(direction!=FacingRight) { FacingRight=direction; ApplyVertices(); }
        }
        public bool HitOpaque(Point point) {
            return InteractionRegion(point)!=null;
        }
        public string InteractionRegion(Point point) {
            if(sprite==null) return null;
            if(Mirrored) point.X=240-point.X;
            Rect area=ImageBounds;
            double u,v;
            if(!rig.TryMapPoint(point.X-area.X,point.Y-area.Y,out u,out v)) return null;
            int x=(int)(u*sprite.Width),y=(int)(v*sprite.Height);
            return sprite.OpaqueAt(x,y) ? rig.InteractionRegion(u,v) : null;
        }
    }
}
