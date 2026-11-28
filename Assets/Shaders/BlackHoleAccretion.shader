Shader "Alcubierre/BlackHoleAccretion"
{
    Properties
    {
        _SpinSpeed ("Accretion Spin Speed", Float) = 1.4
        _InnerColor ("Hot Inner Photon Color", Color) = (1.0, 0.94, 0.78, 1.0)
        _MidColor ("Accretion Plasma Color", Color) = (1.0, 0.48, 0.10, 1.0)
        _OuterColor ("Redshifted Outer Color", Color) = (0.45, 0.08, 0.02, 1.0)
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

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
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            float _SpinSpeed;
            fixed4 _InnerColor;
            fixed4 _MidColor;
            fixed4 _OuterColor;

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float noise2D(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1, 0));
                float c = hash21(i + float2(0, 1));
                float d = hash21(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float fbm2(float2 p)
            {
                float v = 0.0;
                float amp = 0.5;
                for (int i = 0; i < 4; i++)
                {
                    v += amp * noise2D(p);
                    p *= 2.08;
                    amp *= 0.5;
                }
                return v;
            }

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv * 2.0 - 1.0; // [-1, 1]
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 p = i.uv;
                float r = length(p);
                if (r > 0.99) discard;

                // Parámetros de Schwarzschild normalizados:
                // b_crit = 2.598 * r_s (radio aparente de la sombra del agujero negro)
                float bCrit = 0.30;
                float t = _Time.y * _SpinSpeed;

                // 1. Sombra central absoluta (horizonte de eventos + captura de fotones b < b_crit)
                float shadowMask = smoothstep(bCrit - 0.015, bCrit + 0.015, r);

                // 2. Anillo de fotones (órbita inestable en r_ph = 1.5 r_s proyectada en b_crit)
                float photonRing = exp(-pow((r - (bCrit + 0.012)) / 0.018, 2.0));

                // 3. Disco de acreción ecuatorial principal (inclinado) con turbulencia espiral
                float2 diskCoord = float2(p.x, p.y * 4.4);
                float rDisk = length(diskCoord);
                float angle = atan2(diskCoord.y, diskCoord.x);
                float spiral = fbm2(float2(rDisk * 7.0 - t * 0.6, angle * 2.0 + rDisk * 8.0 - t * 1.4));
                float mainDisk = smoothstep(0.95, 0.36, rDisk) * smoothstep(bCrit * 0.72, bCrit + 0.05, rDisk);
                mainDisk *= (0.45 + 0.85 * spiral);

                // 4. Imagen gravitacionalmente curvada (lente de Einstein) del lado trasero del disco sobre y bajo la sombra
                // Deflexión de Einstein: delta_alpha ~ 2*r_s / b doblando la luz por encima y por debajo de los polos
                float lensedRadius = abs(r - (bCrit + 0.085));
                float polarFactor = saturate(abs(p.y) / max(0.08, r));
                float lensedHalo = exp(-pow(lensedRadius / 0.075, 2.0)) * polarFactor * (0.55 + 0.65 * fbm2(float2(r * 9.0, atan2(p.y, p.x) * 3.0 - t)));

                // 5. Asimetría Doppler relativista (lado izquierdo acercándose = más brillante/blanco, derecho alejándose = rojo)
                float doppler = lerp(0.55, 1.55, saturate(0.5 - p.x * 0.72));

                // Mezcla física de colores térmicos del plasma relativista
                float intensity = (mainDisk * 1.35 + lensedHalo * 1.05 + photonRing * 1.85) * doppler;
                float3 plasmaCol = lerp(_OuterColor.rgb, _MidColor.rgb, saturate(intensity * 0.75));
                plasmaCol = lerp(plasmaCol, _InnerColor.rgb, saturate((intensity - 0.85) * 1.15));

                // La parte frontal del disco pasa POR DELANTE de la sombra en p.y < 0.04
                float frontDiskMask = mainDisk * smoothstep(0.06, -0.04, p.y);
                float3 finalCol = plasmaCol * intensity * shadowMask + plasmaCol * frontDiskMask * doppler * 1.25;

                // Sombra negra opaca en el centro + disco luminoso alrededor
                float alpha = saturate((1.0 - shadowMask) + saturate(intensity * 1.15));
                return fixed4(finalCol, alpha);
            }
            ENDCG
        }
    }
}
