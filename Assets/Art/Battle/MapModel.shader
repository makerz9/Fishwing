// 전투 맵 모델용 셰이더. 빛과 그림자는 이미 그림(Base Map)에 그려져 있어서 그대로 보여 주고, 먼 곳만 하늘색으로 흐리게 한다.
// 2D 렌더러는 3D 빛 계산을 하지 않아 기본 Lit 셰이더를 쓰면 모델이 납작한 한 가지 색으로 보인다. 그래서 빛을 미리 그림에 담았다.
Shader "Fishwing/MapModel"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base Map (빛이 그려진 그림)", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint (곱할 색)", Color) = (1, 1, 1, 1)
        _HazeColor ("Haze Color (먼 곳의 색)", Color) = (0.72, 0.945, 0.925, 1)
        _HazeStart ("Haze Start (흐려지기 시작하는 z)", Float) = 12
        _HazeEnd ("Haze End (가장 흐린 z)", Float) = 330
        _HazeMax ("Haze Max (가장 흐릴 때 정도)", Range(0, 1)) = 0.9
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "Universal2D" } // 2D 렌더러가 그리는 패스 이름
            Cull Off // 야자수 잎과 깃발은 얇은 면 한 장이라 뒷면도 보여야 한다
            ZWrite On // 투명 그림들과 같은 순서로 그리지만, 모델끼리는 깊이로 앞뒤를 가린다
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _HazeColor;
                float _HazeStart;
                float _HazeEnd;
                float _HazeMax;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float depth : TEXCOORD1; // 월드 z. 플레이어가 0이고 클수록 멀다
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.depth = positionWS.z;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 color = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
                half haze = saturate((input.depth - _HazeStart) / max(_HazeEnd - _HazeStart, 0.01)) * _HazeMax;
                return half4(lerp(color.rgb, _HazeColor.rgb, haze), 1);
            }
            ENDHLSL
        }
    }
}
