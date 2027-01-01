// 속도 연출(바람 선, 화면 물방울)용 셰이더. 그림에 파티클의 색을 곱해 반투명하게 그린다.
// MapModel 셰이더를 같이 쓰지 않는 이유: 그쪽은 배와 섬을 그리는 불투명 셰이더라 투명한 그림을 그릴 수 없다.
Shader "Fishwing/SpeedEffect"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base Map (투명한 그림)", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "Universal2D" } // 2D 렌더러가 그리는 패스 이름
            Blend SrcAlpha OneMinusSrcAlpha // 투명한 만큼 뒤가 비친다
            Cull Off
            ZWrite Off // 투명해서 깊이를 남기지 않는다
            ZTest LEqual // 배보다 뒤에 있는 선은 배에 가려진다

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR; // 파티클마다 다른 색과 투명도
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * input.color;
            }
            ENDHLSL
        }
    }
}
