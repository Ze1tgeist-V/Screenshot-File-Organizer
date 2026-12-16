using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using System.Xml;

static class IconBuild {
    [STAThread]
    static void Main(string[] args) {
        var doc=new XmlDocument();
        doc.Load("Main.xaml");
        var xml=doc.SelectSingleNode("//*[local-name()='Viewbox' and @*[local-name()='Key']='Mark']");
        var element=(FrameworkElement)XamlReader.Parse(xml.OuterXml);
        var sizes=new[]{16,20,24,32,40,48,64,128,256};
        using(var file=new BinaryWriter(File.Create(args[0]))) {
            file.Write((short)0); file.Write((short)1); file.Write((short)sizes.Length);
            int offset=6+16*sizes.Length;
            foreach(int size in sizes) {
                element.Measure(new Size(size,size));element.Arrange(new Rect(0,0,size,size));element.UpdateLayout();
                var image=new RenderTargetBitmap(size,size,96,96,PixelFormats.Pbgra32);
                image.Render(element);
                var png=new PngBitmapEncoder();
                png.Frames.Add(BitmapFrame.Create(image));
                using(var stream=new MemoryStream()) {
                    png.Save(stream);
                    if(size==256)File.WriteAllBytes(Path.ChangeExtension(args[0],"png"),stream.ToArray());
                    file.Write((byte)size);file.Write((byte)size);file.Write((short)0);
                    file.Write((short)1);file.Write((short)32);file.Write((int)stream.Length);file.Write(offset);
                    long position=file.BaseStream.Position;
                    file.BaseStream.Position=offset;
                    file.Write(stream.ToArray());
                    offset+=(int)stream.Length;
                    file.BaseStream.Position=position;
                }
            }
        }
    }
}
