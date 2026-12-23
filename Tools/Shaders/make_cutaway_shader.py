import glob,re
L=glob.glob("Library/PackageCache/com.unity.render-pipelines.high-definition@*/Runtime/Material/Lit/Lit.shader")[0]
s=open(L,encoding="utf-8-sig").read().replace("\r\n","\n")
s=s.replace('Shader "HDRP/Lit"','// Copy of HDRP/Lit (17.7) without ray tracing. The only change is LitCutaway.hlsl instead of LitData.hlsl.\n// Made by Tools/Shaders/make_cutaway_shader.py, run it again after an HDRP update.\nShader "Rossi/Lit Cutaway"',1)
assert "Rossi/Lit Cutaway" in s
# cut every pass from the ray tracing prepass on
i=s.index('            Name "RayTracingPrepass"'); i=s.rindex("        Pass",0,i)
j=s.index('    FallBack "Hidden/HDRP/FallbackError"')
tail=s[i:j]
k=tail.find('            Name "FullScreenDebug"')
s=s[:i].rstrip()+"\n    }\n\n"+s[j:]
a='"Packages/com.unity.render-pipelines.high-definition/Runtime/Material/Lit/LitData.hlsl"'
n=s.count('#include '+a); s=s.replace('#include '+a,'#include "Assets/_Project/Art/Shaders/LitCutaway.hlsl"')
s=re.sub(r"(Properties\s*\{\n)",r"\1        [HideInInspector] _CutHeight(\"Height of the section cut in metres\", Float) = 1000\n        [HideInInspector] _CutBand(\"Metres of dissolve above the cut\", Float) = 0\n\n",s,count=1)
assert "_CutHeight(" in s
s=s.replace(chr(92)+chr(34),chr(34))
open("Assets/_Project/Art/Shaders/LitCutaway.shader","w",encoding="utf-8",newline="\n").write(s)
print("includes",n,"passes",s.count('            Name "'))
