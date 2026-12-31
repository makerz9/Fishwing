// 해 지도(SeaWorld)의 바다용 셰이더. 물 그림을 흘리고, 섬 둘레의 얕은 물과 거품, 거리 고리, 고른 해역의 테두리, 배가 지나간 물살을 물 위에 그린다.
// 고리나 거품을 따로 모델로 만들지 않은 이유: 물과 함께 일렁여야 물 위에 떠 보이고, 해역을 옮기거나 늘려도 모델을 다시 만들지 않아도 된다.
// 시간은 _Time 대신 _SeaMapTime을 쓴다. 지도가 열린 동안 게임이 멈춰 있어서 _Time도 멈추기 때문이다. _SeaMap으로 시작하는 값은 모두 SeaWorld가 매 프레임 넣는다.
Shader "Fishwing/SeaMapWater"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base Map (물 그림)", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint (곱할 색)", Color) = (1, 1, 1, 1)
        _DeepColor ("Deep Color (마을에서 먼 바다에 곱할 색)", Color) = (0.55, 0.72, 0.9, 1)
        _ShallowColor ("Shallow Color (섬 둘레의 얕은 물)", Color) = (0.45, 0.93, 0.88, 1)
        _TileSize ("Tile Size (물 그림 한 장의 크기, 유닛)", Float) = 19
        _FlowSpeed ("Flow Speed (물결이 흐르는 속도, 유닛/초)", Float) = 0.8
        _Wobble ("Wobble (물결이 일렁이는 폭, 유닛)", Float) = 0.6
        _Sparkle ("Sparkle (반짝임 세기)", Range(0, 2)) = 0.6
        _CloudShade ("Cloud Shade (구름 그림자의 짙기)", Range(0, 1)) = 0.28
        _HazeColor ("Haze Color (먼 곳의 색)", Color) = (0.72, 0.945, 0.925, 1)
        _HazeStart ("Haze Start (흐려지기 시작하는 z)", Float) = 18
        _HazeEnd ("Haze End (가장 흐린 z)", Float) = 130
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
                half4 _DeepColor;
                half4 _ShallowColor;
                half4 _HazeColor;
                float _TileSize;
                float _FlowSpeed;
                float _Wobble;
                float _Sparkle;
                float _CloudShade;
                float _HazeStart;
                float _HazeEnd;
                float _HazeMax;
            CBUFFER_END

            // SeaWorld.Tick이 넣는 값
            float _SeaMapTime; // 지도가 열린 동안 흐른 시간(초)
            float4 _SeaMapShores[8]; // 섬. x, z, 물가까지의 반지름(0이면 없음), 물가 모양 번호
            float4 _SeaMapRings[8]; // 거리 고리. 반지름(0이면 없음), 밝기
            float4 _SeaMapPick; // 고른 해역의 테두리. x, z, 가로 반지름, 앞뒤 반지름
            float4 _SeaMapPickColor; // 그 테두리의 색. a는 세기
            float4 _SeaMapBoat; // 배. x, z, 나아가는 방향 x, z
            float _SeaMapWake; // 물살의 세기. 멈춰 있으면 0

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float time = _SeaMapTime;
                float2 p = input.positionWS.xz;

                // 물 그림 두 장을 크기와 방향을 다르게 흘리고 자리마다 번갈아 보여 준다. 마을 바다(TownWater)와 같은 방법이다
                float2 wobble = float2(sin(p.y * 0.45 + time * 1.1) + sin(p.y * 0.19 - time * 0.7), sin(p.x * 0.35 + time * 0.9) + sin(p.x * 0.16 - time * 1.2)) * _Wobble * 0.5;
                half3 first = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, (p + wobble + float2(time, -time * 0.45) * _FlowSpeed) / _TileSize).rgb;
                half3 second = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, (p * 0.79 - wobble.yx + float2(-time * 0.7, -time * 0.6) * _FlowSpeed) / _TileSize + 0.37).rgb;
                float swap = 0.5 + 0.5 * sin(time * 0.9 + p.x * 0.17 + sin(p.y * 0.22 + time * 0.3) * 1.5);
                half3 color = lerp(first, second, smoothstep(0.15, 0.85, swap));
                color += saturate(first.r * second.r * 6.0 - 0.25) * _Sparkle;
                color *= _BaseColor.rgb * lerp(half3(1, 1, 1), _DeepColor.rgb, smoothstep(10.0, 46.0, length(p)));

                // 천천히 지나가는 구름 그림자
                float shade = sin(p.x * 0.09 - time * 0.12 + sin(p.y * 0.07) * 1.3) * sin(p.y * 0.12 + time * 0.05 + sin(p.x * 0.06) * 1.4);
                color *= 1.0 - smoothstep(0.35, 0.8, shade) * _CloudShade;

                // 섬 둘레: 얕은 물, 물가의 거품, 밖으로 퍼져 나가며 사라지는 거품
                float ripple = sin(p.x * 2.3 + time * 0.8) * sin(p.y * 2.7 - time * 0.6); // 거품 줄을 울퉁불퉁하게 하고 군데군데 끊는다
                float shallow = 0.0;
                float foam = 0.0;
                for (int i = 0; i < 8; i++)
                {
                    float4 shore = _SeaMapShores[i];
                    if (shore.z < 0.01) continue;
                    float2 away = p - shore.xy;
                    float angle = atan2(away.y, away.x);
                    float edge = shore.z * (1.0 + 0.09 * sin(2.0 * angle + shore.w) + 0.06 * sin(3.0 * angle + 2.3 * shore.w) + 0.03 * sin(5.0 * angle + 1.7 * shore.w)); // 섬 모델도 같은 식으로 만들었다. 한쪽만 고치면 거품이 물가에서 떨어진다
                    float gap = length(away) - edge; // 물가에서 바다 쪽으로 떨어진 거리
                    shallow = max(shallow, exp(-max(gap, 0.0) / 1.9));
                    float lap = 0.22 + 0.12 * sin(time * 1.4 + shore.w) + 0.1 * ripple; // 물이 들어왔다 나간다
                    foam = max(foam, 1.0 - smoothstep(lap, lap + 0.12, gap));
                    for (int j = 0; j < 2; j++)
                    {
                        float grow = frac(time * 0.13 + j * 0.5 + shore.w * 0.31); // 0 = 물가에서 막 생김, 1 = 다 퍼져 사라짐
                        float band = abs(gap - 0.3 - grow * 2.4 - ripple * 0.18);
                        foam = max(foam, (1.0 - smoothstep(0.07, 0.17, band)) * smoothstep(-0.5, 0.15, ripple) * (1.0 - grow) * smoothstep(0.0, 0.12, grow) * 0.8);
                    }
                }
                color = lerp(color, _ShallowColor.rgb * (0.82 + color.g * 0.3), shallow * 0.8);

                // 마을에서 같은 거리인 곳을 잇는 점선 고리. 천천히 돈다
                float reach = length(p);
                float turn = atan2(p.y, p.x);
                for (int k = 0; k < 8; k++)
                {
                    float4 ring = _SeaMapRings[k];
                    if (ring.x < 0.01) continue;
                    float off = abs(reach - ring.x + ripple * 0.06);
                    float count = floor(ring.x * 2.4); // 한 바퀴의 점선 수. 정수라야 이어지는 곳이 어긋나지 않는다
                    float dash = abs(frac(turn / 6.2831853 * count + time * 0.12) - 0.5) * 2.0;
                    float stroke = (1.0 - smoothstep(0.13, 0.21, off)) * (1.0 - smoothstep(0.6, 0.72, dash));
                    color = lerp(color, half3(0.85, 1.0, 0.98), stroke * ring.y);
                    color += half3(0.1, 0.3, 0.3) * exp(-off * 1.8) * ring.y * 0.35;
                }

                // 고른 해역을 두르는 테두리
                float2 around = p - _SeaMapPick.xy;
                float2 oval = max(_SeaMapPick.zw, 0.01);
                float inside = max(length(around / oval), 0.001); // 타원 위에서 1
                float rim = abs((inside - 1.0) * inside / max(length(around / (oval * oval)), 0.0001) - 0.14 * sin(time * 3.0)); // 선까지의 실제 거리. 이렇게 구해야 납작한 쪽도 선의 두께가 같다
                float spin = abs(frac(atan2(around.y / oval.y, around.x / oval.x) / 6.2831853 * 14.0 - time * 0.35) - 0.5) * 2.0;
                float mark = (1.0 - smoothstep(0.2, 0.3, rim)) * (1.0 - smoothstep(0.7, 0.8, spin));
                color += _SeaMapPickColor.rgb * exp(-rim * 1.1) * 0.35 * _SeaMapPickColor.a;
                color = lerp(color, _SeaMapPickColor.rgb, mark * _SeaMapPickColor.a);

                // 배 뒤로 벌어지는 물살
                float2 trail = p - _SeaMapBoat.xy;
                float behind = -dot(trail, _SeaMapBoat.zw);
                float side = abs(dot(trail, float2(-_SeaMapBoat.w, _SeaMapBoat.z)));
                float wake = 1.0 - smoothstep(0.16, 0.42, abs(side - 0.6 - max(behind, 0.0) * 0.24 + ripple * 0.12));
                wake = max(wake, (1.0 - smoothstep(0.2, 0.75, side)) * smoothstep(-0.2, 0.5, ripple) * 0.8);
                foam = max(foam, wake * smoothstep(-1.6, 0.4, behind) * exp(-max(behind - 2.0, 0.0) / 5.0) * _SeaMapWake);

                color = lerp(color, half3(0.96, 1.0, 0.99), foam);
                half haze = saturate((p.y - _HazeStart) / max(_HazeEnd - _HazeStart, 0.01)) * _HazeMax;
                return half4(lerp(color, _HazeColor.rgb, haze), 1);
            }
            ENDHLSL
        }
    }
}
