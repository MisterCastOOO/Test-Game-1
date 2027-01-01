Shader "Wanderhold/HeadInjuryGhost"
{
    Properties
    {
        [PerRendererData] _MainTex ("Scene", 2D) = "black" {}
        _MaskTex ("Ghost mask", 2D) = "black" {}
        _Shift ("Shift", Vector) = (0, 0, 0, 0)
        _MaskMapping ("Mask mapping", Vector) = (1, 1, 0, 0)
        _SceneTexel ("Scene texel", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };
            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            sampler2D _MainTex;
            sampler2D _MaskTex;
            float4 _Shift;
            float4 _MaskMapping;
            float4 _SceneTexel;

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 halfTexel = _SceneTexel.xy * 0.5;
                float2 uv = clamp(i.uv - _Shift.xy, halfTexel, 1.0 - halfTexel);
                float3 scene = tex2D(_MainTex, uv).rgb;
                float2 maskUV = i.uv * _MaskMapping.xy + _MaskMapping.zw;
                // Use only the mask alpha. The mask's white RGB is never displayed.
                float alpha = tex2D(_MaskTex, maskUV).a * i.color.a;
                return fixed4(scene, alpha);
            }
            ENDCG
        }
    }
}
