// R = prism relief, G = crystal arrival, B = film arrival, A = rime texture
Texture2D desktop : register(t0);
Texture2D growth : register(t1);
SamplerState linearClamp : register(s0);
cbuffer Frame : register(b0) {
    float2 pixel;
    float progress, seconds;
    float sparkle;
    float2 outputPixel;
    float reserved;
};

float4 Vertex(uint id : SV_VertexID) : SV_Position {
    return float4(id==1 ? 3 : -1, id==2 ? -3 : 1, 0, 1);
}
float4 field(float2 uv) { return growth.SampleLevel(linearClamp,uv,0); }
float prism(float4 g) { return g.r * smoothstep(0,.051,progress-g.g); }
float film(float4 g) {
    float age=saturate(progress)-g.b;
    return smoothstep(0,.14,age)*(.58+.42*smoothstep(.05,.49,age));
}
float height(float4 g) {
    return prism(g)*3.6 + film(g)*(.48+g.a*1.25);
}
float4 Ice(float4 position : SV_Position) : SV_Target {
    float2 uv=position.xy*outputPixel;
    float4 g=field(uv);
    float h=prism(g), frost=film(g);
    float crystal=saturate(2.45*h);
    float coverage=saturate(crystal+frost);
    float baseLod=max(0,log2(max(outputPixel.x/pixel.x,outputPixel.y/pixel.y)));
    float3 original=desktop.SampleLevel(linearClamp,uv,baseLod).rgb;
    [branch] if (coverage<.0001) return float4(original,1);

    float2 slope=float2(
        height(field(uv-float2(pixel.x,0)))-height(field(uv+float2(pixel.x,0))),
        height(field(uv-float2(0,pixel.y)))-height(field(uv+float2(0,pixel.y))));
    float3 N=normalize(float3(slope*.68,1));
    float3 I=float3(0,0,-1);
    float3 T=refract(I,N,1./1.31);
    float2 shift=T.xy*pixel*(3+6*frost+5*crystal)*coverage;
    float late=smoothstep(.57,1,progress);
    float lod=baseLod+(frost*(.68+late*(.88+1.36*g.a))+h*.68)/(1+baseLod*.65);
    float3 through=desktop.SampleLevel(linearClamp,uv+shift,lod).rgb;
    float3 glass=lerp(original,through,saturate(crystal*.73+frost*(.54+.41*late)));

    // Clear ice gets its contrast from grazing reflections and small facets.
    // Keep some of the source even on old, densely frosted surfaces.
    float3 R=reflect(I,N);
    float grazing=1-N.z;
    float strip=1-smoothstep(.03,.24,abs(R.y+.38*R.x+.58));
    float sky=saturate(.52-.52*R.y+.13*R.x);
    float3 environment=lerp(float3(.12,.17,.23),float3(.92,.98,1),sky)+strip*.38;
    float3 light=normalize(float3(-.53,-.75,.61));
    float diffuse=saturate(dot(N,light));
    float spec=pow(saturate(dot(R,light)),24);
    float back=pow(saturate(dot(R,float3(.705,.595,.386))),40);
    float scatter=frost*(.24+.22*late)*(.59+.82*g.a);
    float bright=smoothstep(.68,.99,glass.g);
    float3 silver=float3(.88,.935,.97)*(.84+.18*diffuse+.1*g.a-.14*bright);
    float3 color=lerp(glass,silver,scatter);
    color=lerp(color,float3(.95,.977,1)-bright*.12,crystal*(.49+.21*g.a));
    color=lerp(color,environment,saturate(.46*grazing+.12*crystal)*coverage);
    color+=coverage*(spec*.4+back*.24+strip*.075);
    color+=(diffuse-.55)*(.095*frost+.38*crystal);

    float phase=frac(dot(floor(uv/pixel),float2(.06711056,.00583715)));
    float flash=pow(saturate(cos(phase*137+seconds*2.23)),34);
    color+=sparkle*coverage*flash*smoothstep(.935,.998,frac(phase*52.982))*
        saturate(3*grazing)*float3(.83,.95,1);
    return float4(color,1);
}
