from pathlib import Path
D=Path(__file__).resolve().parent
E=D.parent/'r13_endworld'
s=(E/'Probe.cs').read_text(encoding="utf-8-sig").replace('if(frame!=0 && frame!=count-1)return;','').replace('if(frame==0) active.First=m;',r'''if(active.Name.StartsWith("island")) File.AppendAllText("frames.tsv",active.Name+"\t"+time+"\t"+string.Join("\t",a)+"\n");
        if(frame==0) active.First=m;''').replace('"ew_s1","ew_s2","ew_s3","ew_s4","ew2_s2"','"ew_s2"')
(D/'Probe.cs').write_text(s)
(D/'spots-ew_s2.tsv').write_bytes(b"")
s=(E/'Decoder.cs').read_text(encoding='utf-8-sig')
s=s.replace('for (int i = 0; i < m.VertexCount; i++)','float[,] triV = new float[m.VertexCount,3]; for (int i = 0; i < m.VertexCount; i++)',1).replace('m.Min[axis] = Math.Min','triV[i,axis]=v; m.Min[axis] = Math.Min',1)
s=s.replace('Edge(edges, a, b);',r'''if (kind=="LevelModel.CollisionSkin" || (kind == "AnimatedLevelPart.CollisionSkin" && active.Name.StartsWith("island"))) Console.WriteLine((kind=="LevelModel.CollisionSkin" ? "static"+slot:active.Name)+"\t"+string.Join("\t",new float[]{triV[a,0],triV[a,1],triV[a,2],triV[b,0],triV[b,1],triV[b,2],triV[c,0],triV[c,1],triV[c,2]}));
                    Edge(edges, a, b);''',1)
(D/'Decoder.cs').write_text(s)
(D/'frames.tsv').write_bytes(b'')
