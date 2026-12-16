Shader "Tylerland/DarkRoomFlashlightSprite"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
            "DisableBatching" = "True"
            "RenderPipeline" = "UniversalPipeline"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "DarkRoomFlashlightSprite"

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
            CBUFFER_END

            // Global handheld flashlight uniforms updated every frame by OfficeArtManager
            // _DarkRoomFlashOrigin: xyz = world origin of flashlight lens, w = intensity (0 = OFF, >0 = ON)
            // _DarkRoomFlashDir:    xyz = normalized world aim direction, w = subtle chamber bounce
            // _DarkRoomFlashParams: x = cos(hotInnerAngle), y = cos(hotOuterAngle), z = cos(spillOuterAngle), w = rangeMeters
            // _DarkRoomFlashColor:  rgb = warm tungsten beam tint, a = base dark ambient level
            float4 _DarkRoomFlashOrigin;
            float4 _DarkRoomFlashDir;
            float4 _DarkRoomFlashParams;
            float4 _DarkRoomFlashColor;

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4  color      : COLOR;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4  color      : COLOR;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = input.uv;
                output.color = input.color * _Color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 texCol = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                half4 baseCol = texCol * input.color;

                // Unlit ambient matches original Dark Room dimness (0.055 Linear ~ 0.25 sRGB; 0.25 fallback in Edit Mode)
                float baseAmb = (_DarkRoomFlashParams.w > 0.01) ? _DarkRoomFlashColor.a : 0.25;
                float3 ambient = float3(baseAmb * 0.90, baseAmb * 0.94, baseAmb * 1.08);

                float intensity = _DarkRoomFlashOrigin.w;
                float3 litFactor = ambient;

                if (intensity > 0.001)
                {
                    float3 toFrag = input.positionWS - _DarkRoomFlashOrigin.xyz;
                    float dist = length(toFrag);
                    float3 dirToFrag = toFrag / max(0.0001, dist);

                    float3 flashDir = normalize(_DarkRoomFlashDir.xyz);
                    float cosAng = dot(dirToFrag, flashDir);

                    float cosHotInner = _DarkRoomFlashParams.x;
                    float cosHotOuter = _DarkRoomFlashParams.y;
                    float cosSpillOuter = _DarkRoomFlashParams.z;
                    float maxRange = max(1.0, _DarkRoomFlashParams.w);

                    // 1. Crisp circular center spotlight hotspot
                    float hotspot = smoothstep(cosHotOuter, cosHotInner, cosAng);

                    // 2. Soft outer optical spill fading smoothly into the dark room
                    float spill = smoothstep(cosSpillOuter, cosHotOuter, cosAng) * 0.28;

                    // 3. Subtle flashlight reflector ring around the hotspot edge
                    float ringDist = abs(cosAng - lerp(cosHotOuter, cosHotInner, 0.20));
                    float lensRing = saturate(1.0 - ringDist * 110.0) * 0.07;

                    // 4. Calibrated distance falloff so the 4.65m front wall, doorway & animatronic illuminate at full crisp brightness
                    float distRatio = saturate(dist / maxRange);
                    float atten = 1.0 - distRatio * distRatio;

                    // Minimal indirect chamber bounce so unlit corners remain genuinely dark
                    float bounce = _DarkRoomFlashDir.w * (1.0 - distRatio);

                    float beam = (hotspot * 1.10 + spill + lensRing) * atten;
                    litFactor += _DarkRoomFlashColor.rgb * (beam + bounce) * intensity;
                }

                baseCol.rgb *= min(litFactor, 1.15);
                return baseCol;
            }
            ENDHLSL
        }
    }
    Fallback "Sprites/Default"
}
