// R = rime relief, G = rime arrival, B = film arrival, A = etched glass texture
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
float rime(float4 g) { return g.r * smoothstep(0,.061,progress-g.g); }
float film(float4 g) {
    float age=saturate(progress)-g.b;
    return smoothstep(0,.14,age)*(.58+.42*smoothstep(.05,.49,age));
}
float height(float4 g) {
    return rime(g)*2.15 + film(g)*(.36+g.a*1.08);
}
float4 Ice(float4 position : SV_Position) : SV_Target {
    float2 uv=position.xy*outputPixel;
    float4 g=field(uv);
    float bank=rime(g), frost=film(g);
    float coverage=saturate(3.1*bank+frost);
    float baseLod=max(0,log2(max(outputPixel.x/pixel.x,outputPixel.y/pixel.y)));
    float3 original=desktop.SampleLevel(linearClamp,uv,baseLod).rgb;
    [branch] if (coverage<.0001) return float4(original,1);

    // Central differences across the growing ice, including its advancing lip.
    float2 dx=float2(pixel.x,0)*1.35, dy=float2(0,pixel.y)*1.35;
    float2 slope=float2(height(field(uv-dx))-height(field(uv+dx)),
                        height(field(uv-dy))-height(field(uv+dy)));
    float3 N=normalize(float3(slope*1.2,1));
    float3 I=float3(0,0,-1);
    float3 T=refract(I,N,1./1.31);
    float late=smoothstep(.57,1,progress);
    float thickness=saturate(bank*1.23+frost*(.16+.53*g.a));
    float2 shift=T.xy*pixel*(1+17*thickness);
    float blur=.17*thickness+frost*(.27+late*(.48+g.a));
    float3 through=desktop.SampleLevel(linearClamp,uv+shift,baseLod+blur).rgb;
    float3 glass=lerp(original,through,saturate(3.25*bank+frost*(.68+.32*late)));

    // A wider mip integrates light from nearby pixels. Milky rime mixes
    // this soft transmitted light with cool diffuse light from above.
    float3 diffuse=desktop.SampleLevel(linearClamp,uv+shift*.4,baseLod+2+2*thickness).rgb;
    float bright=smoothstep(.64,.99,diffuse.g);
    float3 sky=float3(.84,.935,1)-bright*.125;
    float3 milk=lerp(diffuse,sky,.82);
    float scatter=saturate(bank*(.66+.54*g.a)+frost*(.21+.34*late)*(.55+.97*g.a));
    float3 color=lerp(glass,milk,scatter);

    float3 R=reflect(I,N);
    float grazing=1-N.z;
    float fresnel=.025+.66*grazing*grazing;
    float3 light=normalize(float3(-.53,-.75,.61));
    float side=dot(N,light);
    float spec=pow(saturate(dot(R,light)),32);
    float back=pow(saturate(dot(R,float3(.705,.595,.386))),56);
    float3 environment=lerp(float3(.16,.25,.37),float3(.88,.96,1),saturate(.52-.52*R.y+.13*R.x));
    color=lerp(color,environment,fresnel*coverage);
    color+=coverage*((side-.55)*(.068+.13*bank)+spec*.29+back*.16);

    float phase=frac(dot(floor(uv/pixel),float2(.06711056,.00583715)));
    float flash=pow(saturate(cos(phase*137+seconds*2.23)),34);
    color+=sparkle*coverage*flash*smoothstep(.935,.998,frac(phase*52.982))*
        saturate(4*grazing)*float3(.83,.95,1);
    return float4(color,1);
}
