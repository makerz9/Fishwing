// 마을 바다와 거품용 셰이더. 그림을 물결처럼 흘리고, 수면 전체를 천천히 올렸다 내린다.
// 바다판은 한 장으로 계속 이어져 있어서 오브젝트를 옮기는 대신 셰이더가 그림과 점의 위치를 움직인다. 스크립트가 필요 없고 편집 화면에서도 확인할 수 있다.
// 쓰는 재질: TownSea(바다), TownFoam(물가 거품), TownWave(먼 물결). 세 재질의 Tide, Tide Speed가 같아야 거품이 수면에 붙어 있다.
// 전투 맵 바다는 MapModel 셰이더를 그대로 쓴다.
Shader "Fishwing/TownWater"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base Map (물 그림)", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint (곱할 색)", Color) = (1, 1, 1, 1)
        [Toggle] _Flow ("Flow (그림을 흘릴지. 바다만 1)", Float) = 0
        _TileSize ("Tile Size (바다 그림 한 장의 크기, 유닛)", Vector) = (13, 15, 0, 0)
        _FlowSpeed ("Flow Speed (물결이 흐르는 속도, 유닛/초)", Float) = 0.55
        _Wobble ("Wobble (물결이 일렁이는 폭, 유닛)", Float) = 0.45
        _Sparkle ("Sparkle (반짝임 세기)", Range(0, 2)) = 0.6
        _Tide ("Tide (수면이 오르내리는 높이, 유닛)", Float) = 0.09
        _TideSpeed ("Tide Speed (오르내리는 빠르기)", Float) = 1.3
        _Lap ("Lap (물가 거품이 밀려오는 거리, 유닛)", Float) = 0
        _Drift ("Drift (먼 물결이 좌우로 움직이는 거리, 유닛)", Float) = 0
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
            Cull Off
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
                float4 _TileSize;
                half4 _HazeColor;
                float _Flow;
                float _FlowSpeed;
                float _Wobble;
                float _Sparkle;
                float _Tide;
                float _TideSpeed;
                float _Lap;
                float _Drift;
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
                float3 positionWS : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 world = TransformObjectToWorld(input.positionOS.xyz);
                float time = _Time.y;

                // 수면 높이. 빠르기가 다른 두 물결을 더해 똑같이 반복되는 느낌을 줄인다(0~1)
                // 0 아래로 내려가지 않게 한 이유: 부두 기둥과 모래는 물에 잠긴 부분이 어둡게 그려져 있어서, 물이 더 내려가면 그 부분이 드러난다
                float tide = (sin(time * _TideSpeed) * 0.7 + sin(time * _TideSpeed * 0.63 + 1.7) * 0.3) * 0.5 + 0.5;
                world.y += tide * _Tide;

                // 물가 거품은 수면이 오르면 땅 쪽으로 밀려온다. 앞 물가에서는 안쪽(+z), 부두 옆 물가(z가 큰 곳)에서는 왼쪽(-x)이 땅이다
                float side = smoothstep(-2.0, 3.0, world.z);
                world.xz += float2(-side, 1.0 - side) * tide * _Lap;

                // 먼 물결은 오브젝트마다 다른 박자로 좌우로 움직인다
                float3 origin = float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23);
                world.x += sin(time * 0.45 + origin.x * 1.7) * _Drift;

                output.positionWS = world;
                output.positionCS = TransformWorldToHClip(world);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 color;
                if (_Flow > 0.5)
                {
                    float time = _Time.y;
                    float2 p = input.positionWS.xz;
                    // 그림을 좌우로 구불구불 일그러뜨린다. 그냥 밀기만 하면 물이 아니라 바닥이 움직이는 것처럼 보인다
                    float2 wobble = float2(sin(p.y * 0.9 + time * 1.1) + sin(p.y * 0.37 - time * 0.7), sin(p.x * 0.7 + time * 0.9) + sin(p.x * 0.31 - time * 1.2)) * _Wobble * 0.5;
                    // 같은 그림 두 장을 크기와 방향을 다르게 흘린다
                    half3 first = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, (p + wobble + float2(time, -time * 0.45) * _FlowSpeed) / _TileSize.xy).rgb;
                    half3 second = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, (p * 0.79 - wobble.yx + float2(-time * 0.7, -time * 0.6) * _FlowSpeed) / _TileSize.xy + 0.37).rgb;
                    // 자리마다 두 장이 번갈아 나타나서 하얀 물결 무늬가 생겼다 사라진다
                    float swap = 0.5 + 0.5 * sin(time * 0.9 + p.x * 0.33 + sin(p.y * 0.45 + time * 0.3) * 1.5);
                    color = lerp(first, second, smoothstep(0.15, 0.85, swap));
                    color += saturate(first.r * second.r * 6.0 - 0.25) * _Sparkle; // 두 장의 밝은 줄이 만나는 곳만 반짝인다
                }
                else
                {
                    color = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                }
                color *= _BaseColor.rgb;
                half haze = saturate((input.positionWS.z - _HazeStart) / max(_HazeEnd - _HazeStart, 0.01)) * _HazeMax;
                return half4(lerp(color, _HazeColor.rgb, haze), 1);
            }
            ENDHLSL
        }
    }
}
