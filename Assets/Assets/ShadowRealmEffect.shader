Shader "Unlit/ShadowRealmEffect"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _NoiseTex ("Noise Texture", 2D) = "white" {}
        _DistortionStrength ("Distortion Strength", Range(0, 0.1)) = 0.05
        _DistortionSpeed ("Distortion Speed", Range(0, 2)) = 1
        _BaseColor ("Base Color", Color) = (0, 0, 0, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 100

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float2 uv : TEXCOORD0;
                float4 vertex : SV_POSITION;
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            sampler2D _NoiseTex;
            float _DistortionStrength;
            float _DistortionSpeed;
            float4 _BaseColor;

            v2f vert (appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                // Sample noise texture for distortion
                float2 noiseUV = i.uv + _Time.y * _DistortionSpeed;
                float noise = tex2D(_NoiseTex, noiseUV).r;
                float2 distortedUV = i.uv + noise * _DistortionStrength;

                // Sample main texture with distortion
                fixed4 col = tex2D(_MainTex, distortedUV);
                // Blend with black base color
                col = lerp(col, _BaseColor, 0.9);
                return col;
            }
            ENDCG
        }
    }
}