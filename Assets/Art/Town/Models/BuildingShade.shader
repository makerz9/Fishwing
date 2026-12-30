// 마을 건물(서점, 상점, 여관) 모델용 셰이더. 모델의 색은 그대로 두고, 면이 향한 방향에 따라 밝기를 바꿔 입체로 보이게 한다.
// 2D 렌더러는 3D 빛 계산을 하지 않아 원래 재질로는 건물이 납작한 한 가지 색으로 보인다.
// 배경 모델(MapModel)처럼 빛을 그림에 굽지 않은 이유: 건물은 직접 만든 모델이라 바꿔 넣을 때마다 다시 굽지 않아도 되어야 한다.
// 해의 방향과 색은 배경 모델을 구울 때 쓴 것과 같다. BuildingShade.cs가 건물의 재질을 이 셰이더로 바꾼다.
Shader "Fishwing/BuildingShade"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base Map (간판 글씨 같은 그림)", 2D) = "white" {}
        [MainColor] _BaseColor ("Base Color (원래 재질의 색)", Color) = (1, 1, 1, 1)
        _SunDirection ("Sun Direction (해가 있는 쪽)", Vector) = (-0.5, 0.95, -0.75, 0)
        _SunColor ("Sun Color (햇빛 색)", Color) = (0.94, 0.905, 0.83, 1)
        _SkyColor ("Sky Color (위를 보는 면에 더하는 빛)", Color) = (0.79, 0.88, 0.965, 1)
        _GroundColor ("Ground Color (아래를 보는 면에 더하는 빛)", Color) = (0.76, 0.725, 0.68, 1)
        _FootShade ("Foot Shade (바닥 가까이 어두운 정도)", Range(0, 1)) = 0.28
        _FootHeight ("Foot Height (어두운 곳의 높이, 유닛)", Float) = 1.4
        _Saturation ("Saturation (색의 진하기, 1이면 원래 색)", Range(0, 2)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "Universal2D" } // 2D 렌더러가 그리는 패스 이름
            Cull Off
            ZWrite On // 배경 모델과 서로 앞뒤를 가린다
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
                float4 _SunDirection;
                half4 _SunColor;
                half4 _SkyColor;
                half4 _GroundColor;
                half _FootShade;
                float _FootHeight;
                half _Saturation;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR; // 여관 모델은 재질 없이 꼭짓점에 색이 들어 있다
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.color = input.color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 color = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb * input.color.rgb;
                half gray = dot(color, half3(0.2126, 0.7152, 0.0722));
                color = max(lerp(gray.xxx, color, _Saturation), 0);

                // 모델 파일에 면의 방향(노멀)이 들어 있지 않아서, 옆 픽셀과의 위치 차이로 면의 방향을 구한다
                float3 normal = normalize(cross(ddx(input.positionWS), ddy(input.positionWS)));
                float3 toCamera = _WorldSpaceCameraPos - input.positionWS;
                normal *= dot(normal, toCamera) < 0 ? -1 : 1; // 보이는 면은 늘 카메라 쪽을 향한다

                half3 light = lerp(_GroundColor.rgb, _SkyColor.rgb, normal.y * 0.5 + 0.5);
                light += _SunColor.rgb * saturate(dot(normal, normalize(_SunDirection.xyz)));
                light *= 1 - _FootShade * saturate(1 - input.positionWS.y / max(_FootHeight, 0.01));
                return half4(color * light, 1);
            }
            ENDHLSL
        }
    }
}
