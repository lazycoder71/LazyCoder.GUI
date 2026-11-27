// Dual Kawase blur, run through Graphics.Blit by GuiNavPageBackgroundBlur.
// Pass 0 halves the resolution (5 taps), pass 1 doubles it (8 taps): a few cheap
// passes on shrinking targets give a wide blur at a fraction of a Gaussian's cost.
// Built on UnityCG.cginc so it works with any render pipeline.
Shader "Hidden/LazyCoder/UI/BlurDualKawase"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
    }

    CGINCLUDE

    #include "UnityCG.cginc"

    sampler2D _MainTex;
    float4 _MainTex_TexelSize;
    float _Offset;

    struct Attributes
    {
        float4 vertex : POSITION;
        float2 uv : TEXCOORD0;
    };

    struct Varyings
    {
        float4 pos : SV_POSITION;
        float2 uv : TEXCOORD0;
    };

    Varyings Vert(Attributes input)
    {
        Varyings output;
        output.pos = UnityObjectToClipPos(input.vertex);
        output.uv = input.uv;
        return output;
    }

    half4 FragDown(Varyings input) : SV_Target
    {
        float2 uv = input.uv;
        float2 d = _MainTex_TexelSize.xy * 0.5 * _Offset;

        half3 sum = tex2D(_MainTex, uv).rgb * 4.0;
        sum += tex2D(_MainTex, uv - d).rgb;
        sum += tex2D(_MainTex, uv + d).rgb;
        sum += tex2D(_MainTex, uv + float2(d.x, -d.y)).rgb;
        sum += tex2D(_MainTex, uv - float2(d.x, -d.y)).rgb;

        // UI leaves arbitrary alpha in the back buffer; the RawImage must stay opaque
        return half4(sum * 0.125, 1.0);
    }

    half4 FragUp(Varyings input) : SV_Target
    {
        float2 uv = input.uv;
        float2 d = _MainTex_TexelSize.xy * 0.5 * _Offset;

        half3 sum = tex2D(_MainTex, uv + float2(-d.x * 2.0, 0.0)).rgb;
        sum += tex2D(_MainTex, uv + float2(-d.x, d.y)).rgb * 2.0;
        sum += tex2D(_MainTex, uv + float2(0.0, d.y * 2.0)).rgb;
        sum += tex2D(_MainTex, uv + float2(d.x, d.y)).rgb * 2.0;
        sum += tex2D(_MainTex, uv + float2(d.x * 2.0, 0.0)).rgb;
        sum += tex2D(_MainTex, uv + float2(d.x, -d.y)).rgb * 2.0;
        sum += tex2D(_MainTex, uv + float2(0.0, -d.y * 2.0)).rgb;
        sum += tex2D(_MainTex, uv + float2(-d.x, -d.y)).rgb * 2.0;

        return half4(sum / 12.0, 1.0);
    }

    ENDCG

    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        ZTest Always ZWrite Off Cull Off

        Pass
        {
            Name "Down"
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment FragDown
            ENDCG
        }

        Pass
        {
            Name "Up"
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment FragUp
            ENDCG
        }
    }
}
