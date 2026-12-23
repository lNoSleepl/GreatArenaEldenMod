using SoulsFormats;
using System.Buffers.Binary;
using System.Text;
using System.Xml.Linq;

partial class Program
{
    // Generate the variant only from the player's installed data. No game
    // binaries are distributed with the installer or written into Game.
    static void DoomedStyle()
    {
        foreach(var lod in new[]{"","_l"})
        {
            string model=$"WP_A_{doomedModel}";
            var parts=BND4.Read(Get($"parts/wp_a_0550{lod}.partsbnd.dcx"));
            foreach(var file in parts.Files)
            {
                file.Name=file.Name.Replace("WP_A_0550",model);
                if(file.ID==100)
                {
                    var tpf=TPF.Read(file.Bytes);
                    foreach(var texture in tpf.Textures)
                        texture.Name=texture.Name.Replace("WP_A_0550",model);
                    var albedo=tpf.Textures.Single(t=>t.Name==model+"_a"+lod);
                    var pixels=albedo.Bytes.ToArray();
                    Check(BitConverter.ToInt32(pixels,128)==72 && (pixels.Length-148)%8==0,"Expected sRGB BC1 blade");
                    for(int pos=148;pos<pixels.Length;pos+=8)
                        TemperSteel(pixels.AsSpan(pos,8));
                    albedo.Bytes=pixels;
                    file.Bytes=tpf.Write();
                }
                if(file.ID is 200 or 201)
                {
                    var mesh=FLVER2.Read(file.Bytes);
                    foreach(var mat in mesh.Materials)
                    foreach(var tex in mat.Textures)
                    {
                        // Keep the original MATBIN shader. Override its default
                        // paths on the new meshes, including the scabbard.
                        string suffix=tex.ParamName switch {
                            "C_DetailBlend__snp_Texture2D_7_AlbedoMap"=>"a",
                            "C_DetailBlend__snp_Texture2D_0_NormalMap"=>"n",
                            "C_DetailBlend__snp_Texture2D_3_MetallicMap"=>"m",
                            _=>null
                        };
                        if(suffix!=null && string.IsNullOrEmpty(tex.Path))
                            tex.Path=$@"N:\GR\data\Model\parts\Weapon\{model}\tex\{model}_{suffix}.tif";
                    }
                    file.Bytes=mesh.Write();
                }
            }
            Directory.CreateDirectory(target+"parts");
            parts.Write(target+$"parts/wp_a_{doomedModel}{lod}.partsbnd.dcx");
        }
        foreach(string quality in new[]{"hi","low"}) DoomedIcon(quality);
    }

    static void TemperSteel(Span<byte> block)
    {
        static ushort Violet(int v)
        {
            int r=v>>11, g=(v>>5)&63, b=v&31;
            int light=(r+g+b)/4;
            return (ushort)(((r+light)*30/100<<11) | ((g+2*light)*24/100<<5) | ((b+light)*40/100));
        }
        int a=BinaryPrimitives.ReadUInt16LittleEndian(block);
        int b=BinaryPrimitives.ReadUInt16LittleEndian(block[2..]);
        int x=Violet(a),y=Violet(b);
        // Endpoint ordering selects opaque vs cutout interpolation in BC1.
        if((a>b)!=(x>y))
        {
            (x,y)=(y,x);
            for(int i=4;i<8;i++)
            {
                int lo=block[i]&0x55;
                int swap=a>b?0x55:0x55&~(block[i]>>1);
                block[i]=(byte)((block[i]&0xaa)|(lo^swap));
            }
        }
        if(a>b && x==y) x++;
        BinaryPrimitives.WriteUInt16LittleEndian(block,(ushort)x);
        BinaryPrimitives.WriteUInt16LittleEndian(block[2..],(ushort)y);
    }

    static void DoomedIcon(string quality)
    {
        string dir="menu/"+quality+"/", layout=dir+"01_common.sblytbnd.dcx", atlas=dir+"01_common.tpf.dcx";
        var ui=BND4.Read(Get(layout));
        var file=ui.Files.Single(f=>f.Name.EndsWith(@"\SB_Icon_03.layout"));
        string name=$"MENU_ItemIcon_{doomedIcon}.png";
        Check(!ui.Files.Any(f=>Encoding.UTF8.GetString(f.Bytes.ToArray()).Contains(name)),"Katana icon collision");
        string text=Encoding.UTF8.GetString(file.Bytes.ToArray());
        var sheet=XElement.Parse(text.TrimEnd('\0'));
        var rect=sheet.Elements().Single(x=>(string)x.Attribute("name")=="MENU_ItemIcon_10320.png");
        int Coord(XElement e,string key)=>(int)e.Attribute(key);
        int sx=Coord(rect,"x"),sy=Coord(rect,"y");
        const int x=3772,y=656,size=160;
        Check(Coord(rect,"width")==size && Coord(rect,"height")==size && sx%4==0 && sy%4==0 &&
            sheet.Elements().All(r=>Coord(r,"x")+Coord(r,"width")<=x-4 || Coord(r,"x")>=x+size+4 ||
                Coord(r,"y")+Coord(r,"height")<=y-4 || Coord(r,"y")>=y+size+4),"Icon atlas layout");
        var entry=new XElement(rect);
        entry.SetAttributeValue("name",name);
        entry.SetAttributeValue("x",x);
        entry.SetAttributeValue("y",y);
        file.Bytes=Encoding.UTF8.GetBytes(text.Insert(text.IndexOf("</TextureAtlas>",StringComparison.Ordinal),
            "\t"+entry.ToString(SaveOptions.DisableFormatting)+"\n"));
        var tpf=TPF.Read(Get(atlas));
        var page=tpf.Textures.Single(t=>t.Name=="SB_Icon_03");
        var data=page.Bytes.ToArray();
        Check(BitConverter.ToInt32(data,128)==98 && BitConverter.ToInt32(data,16)==4096 &&
            BitConverter.ToInt32(data,12)==2048 && BitConverter.ToInt32(data,28)==1,"Expected single-mip BC7 atlas");
        int Offset(int u,int v)=>148+(v/4*1024+u/4)*16;
        for(int i=0;i<size;i+=4)
        for(int j=0;j<size;j+=4)
        {
            var dest=data.AsSpan(Offset(x+i,y+j),16);
            data.AsSpan(Offset(sx+i,sy+j),16).CopyTo(dest);
            TintIconBlock(dest);
        }
        page.Bytes=data;
        Directory.CreateDirectory(target+dir);
        ui.Write(target+layout);
        tpf.Write(target+atlas);
    }

    // BC7 stores endpoints grouped by channel. Leave partitions, indices,
    // opacity, shared precision bits and the original icon untouched.
    static void TintIconBlock(Span<byte> block)
    {
        int mode=System.Numerics.BitOperations.TrailingZeroCount((uint)block[0]);
        if(mode>7) return;
        ReadOnlySpan<int> widths=[4,6,5,7,5,7,7,5];
        ReadOnlySpan<int> counts=[6,4,6,4,2,2,2,4];
        ReadOnlySpan<int> starts=[5,8,9,10,8,8,7,14];
        int rotation=mode is 4 or 5?(block[0]>>(mode+1))&3:0;
        int bit=starts[mode];
        for(int c=1;c<=(rotation==0?3:4);c++)
        {
            int width=c==4?(mode==4?6:8):widths[mode];
            for(int n=0;n<counts[mode];n++,bit+=width)
            {
                if(c==rotation) continue;
                int channel=c==4?rotation:c;
                int shift=bit%8, mask=(1<<width)-1;
                var pair=block[(bit/8)..];
                int v=BinaryPrimitives.ReadUInt16LittleEndian(pair);
                int original=(v>>shift)&mask;
                int value=original*(channel==1?64:channel==2?52:89)/100;
                BinaryPrimitives.WriteUInt16LittleEndian(pair,(ushort)((v&~(mask<<shift))|(value<<shift)));
            }
        }
    }
}
