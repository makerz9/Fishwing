// 마을 나무, 수풀, 풀잎용 셰이더. MapModel처럼 빛이 그려진 그림을 그대로 보여 주면서, 바람에 흔들리게 한다.
// 뿌리는 그대로 두고 위로 갈수록 많이 옮긴다. 뼈대(애니메이션)를 만들지 않아도 되고, 나무가 많아도 스크립트가 돌지 않는다.
// 해 지도(SeaWorld)의 나무도 쓴다. 지도는 게임이 멈춘 채 열려서 On Map을 켜 둔다.
// 전투 맵의 야자수와 수풀은 MapModel 재질을 그대로 써서 흔들리지 않는다.
Shader "Fishwing/TownSway"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base Map (빛이 그려진 그림)", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint (곱할 색)", Color) = (1, 1, 1, 1)
        _Sway ("Sway (꼭대기가 흔들리는 거리, 유닛)", Float) = 0.15
        _SwayHeight ("Sway Height (가장 많이 흔들리는 높이, 유닛. 0이면 전체가 똑같이)", Float) = 4
        _SwaySpeed ("Sway Speed (흔들리는 빠르기)", Float) = 1.3
        _Flutter ("Flutter (잎이 파르르 떨리는 거리, 유닛)", Float) = 0.02
        [Toggle] _OnMap ("On Map (해 지도의 나무면 1. 게임이 멈춰도 흔들린다)", Float) = 0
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
            Cull Off // 야자수 잎은 얇은 면 한 장이라 뒷면도 보여야 한다
            ZWrite On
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
                float _Sway;
                float _SwayHeight;
                float _SwaySpeed;
                float _Flutter;
                float _OnMap;
                float _HazeStart;
                float _HazeEnd;
                float _HazeMax;
            CBUFFER_END

            float _SeaMapTime; // 해 지도가 열린 동안 흐른 시간. SeaWorld가 넣는다. _Time은 게임이 멈추면 같이 멈춘다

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
                float depth : TEXCOORD1; // 월드 z
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 world = TransformObjectToWorld(input.positionOS.xyz);
                float time = lerp(_Time.y, _SeaMapTime, _OnMap) * _SwaySpeed;

                // 위로 갈수록 1에 가까워진다. 제곱을 해서 줄기 아래는 거의 안 움직이고 꼭대기에서 휘어진다
                float weight = _SwayHeight > 0.01 ? saturate(input.positionOS.y / _SwayHeight) : 1.0;
                weight *= weight;

                // 자리마다 박자를 다르게 해서 나무가 한꺼번에 똑같이 움직이지 않고, 바람이 왼쪽에서 오른쪽으로 지나가는 것처럼 보인다
                float phase = -world.x * 0.22 + world.z * 0.31;
                float wind = sin(time + phase) * 0.55 + sin(time * 1.73 + phase * 1.9 + 1.1) * 0.3 + 0.15; // 더한 0.15만큼 바람 부는 쪽으로 기울어 있다
                float flutter = sin(time * 4.3 + world.x * 3.1 + world.y * 4.7 + world.z * 2.3) * _Flutter;
                world.x += (wind * _Sway + flutter) * weight;
                world.y += flutter * 0.8 * weight;
                world.z += sin(time * 0.8 + phase * 1.4) * _Sway * 0.3 * weight;

                output.positionCS = TransformWorldToHClip(world);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.depth = world.z;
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
