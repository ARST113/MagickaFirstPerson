from pathlib import Path
D=Path(__file__).resolve().parent
E=D.parent/'r13_endworld'
s=(D.parent/'r13_ewcontrol/Probe.cs').read_text(encoding="utf-8-sig").replace('ew_s2','bf_s3')
s=s.replace('if(active.Name.StartsWith("island")) File.AppendAllText("frames.tsv",active.Name+', 'if(chain[0].Name=="gate") File.AppendAllText("frames.tsv",active.Name+')
s=s.replace('if(active.Hidden.Contains(pair.Key))continue;','''if(active.Hidden.Contains(pair.Key))continue;
                if(end==0 && chain[0].Name=="gate"){
                    using(var w=new StreamWriter("leaves.tsv",true)){
                      foreach(var vtx in pair.Value) w.WriteLine("{0} {1} {2:R} {3:R} {4:R}",active.Name,pair.Key,vtx.X,vtx.Y,vtx.Z);
                    }
                }''')
(D/'Probe.cs').write_text(s)
(D/'spots-bf_s3.tsv').write_bytes(b"")
s=(E/'Decoder.cs').read_text(encoding='utf-8-sig')
s=s.replace('BiTreeNode(field + " node", ib, 0);','''if(id==17 || id==0 || id==1) {
                File.WriteAllBytes("root"+id+".bin",vb.Data);
                Console.WriteLine("node "+id+" stride "+stride+" vertices "+vertices);
            }
            BiTreeNode(field + " node", ib, 0);''')
(D/'Decoder.cs').write_text(s)
(D/'frames.tsv').write_bytes(b'')
(D/'leaves.tsv').write_bytes(b'')
s=(D/'Decoder.cs').read_text()
s=s.replace('Str(field + " name");\n        Vector(field + " position"); Vector(field + " direction");','''var lightName=Str(field+" name");
        float[] pos=Peek(6);
        Vector(field + " position"); Vector(field + " direction");''')
s=s.replace('Floats(1, field + " range/radius");','float range=Peek(1)[0]; Floats(1, field + " range/radius");')
s=s.replace('Vector(field + " diffuse"); Vector(field + " ambient");','''Console.WriteLine("light "+lightName+" "+type+" "+range+" "+String.Join(" ",pos)+" "+String.Join(" ",Peek(6)));
        Vector(field + " diffuse"); Vector(field + " ambient");''')
(D/'Decoder.cs').write_text(s)
s=(D.parents[1]/'rebuild_all/enclosures/auto_eye_clearance_preflight/SourceXnb.cs').read_text(encoding="utf-8-sig")
s=s.replace('OriginalLevel level=new OriginalLevel {sha256=actual,','''if (xnb.Contains("orc_fort")) {
         using(var rd=new BinaryReader(new MemoryStream(expanded))){
           int n=Seven(rd); for(int i=0;i<n;i++){rd.ReadString();rd.ReadInt32();}
           Seven(rd);Seven(rd);Console.WriteLine("texture "+rd.ReadInt32()+" "+rd.ReadInt32()+" "+rd.ReadInt32()+" "+rd.ReadInt32());
           File.WriteAllBytes("texsamples.bin",rd.ReadBytes(rd.ReadInt32()));
         }
         return null;
        }
        OriginalLevel level=new OriginalLevel {sha256=actual,''')
(D/'SourceXnb.cs').write_text(s)
s=(D/'Probe.cs').read_text().replace('SequentialLevelModelDecoder.Probe(args[0],args[1]);','''SequentialLevelModelDecoder.Probe(args[0],args[1]);
 string tex=Path.Combine(args[0],"../Textures/Object/Structure/orc_fort00_0.xnb"); SourceXnb.Load(tex, SourceXnb.FileSHA(tex));''')
(D/'Probe.cs').write_text(s)
