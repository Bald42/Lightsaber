// Свечение следа от меча: без освещения, аддитивное смешивание — яркость складывается с фоном,
// поэтому Bloom подхватывает цвет (он HDR, больше 1). Затухание по возрасту точки следа приходит
// в альфе вершинного цвета (SaberTrail.cs), по длине клинка — из UV.y (0 — основание, 1 — кончик).
Shader "Lightsaber/SaberTrailGlow"
{
	Properties
	{
		[HDR] _Color ("Color", Color) = (0.3, 1.5, 5, 1)
		_BaseFade ("Base Brightness", Range(0, 1)) = 0.35
	}

	SubShader
	{
		Tags
		{
			"RenderType" = "Transparent"
			"Queue" = "Transparent"
			"RenderPipeline" = "UniversalPipeline"
		}

		Pass
		{
			Name "SaberTrailGlow"

			Blend SrcAlpha One
			ZWrite Off
			Cull Off

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag

			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

			CBUFFER_START(UnityPerMaterial)
				half4 _Color;
				half _BaseFade;
			CBUFFER_END

			struct Attributes
			{
				float4 positionOS : POSITION;
				half4 color : COLOR;
				float2 uv : TEXCOORD0;
			};

			struct Varyings
			{
				float4 positionCS : SV_POSITION;
				half4 color : COLOR;
				float2 uv : TEXCOORD0;
			};

			Varyings vert(Attributes input)
			{
				Varyings output;
				output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
				output.color = input.color;
				output.uv = input.uv;
				return output;
			}

			half4 frag(Varyings input) : SV_Target
			{
				// Основание клинка тусклее, кончик ярче: он быстрее и оставляет более длинный след.
				half bladeFade = lerp(_BaseFade, 1.0h, input.uv.y);
				return half4(_Color.rgb, input.color.a * bladeFade);
			}
			ENDHLSL
		}
	}
}
