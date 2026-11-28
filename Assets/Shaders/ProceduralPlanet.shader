Shader "Alcubierre/ProceduralPlanet"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.2, 0.5, 0.85, 1)
        _SecondaryColor ("Secondary Color", Color) = (0.15, 0.45, 0.2, 1)
        _RimColor ("Atmosphere Rim Color", Color) = (0.35, 0.85, 1.0, 1)
        _RimPower ("Rim Power", Range(0.5, 8.0)) = 3.0
        _RimIntensity ("Rim Intensity", Range(0.0, 2.5)) = 0.85
        _Style ("Planet Style (0=Sun,1=Earth,2=Rocky,3=Mars,4=Gas,5=BlackHole)", Float) = 2
        _SunDir ("Sun Direction", Vector) = (0.6, 0.4, 0.7, 0)
        _SpinSpeed ("Internal Flow Speed", Float) = 0.15
        _UnlitMap ("2D Map Fully Lit Mode", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 100

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 objPos : TEXCOORD0;
                float3 worldNormal : TEXCOORD1;
                float3 viewDir : TEXCOORD2;
            };

            fixed4 _BaseColor;
            fixed4 _SecondaryColor;
            fixed4 _RimColor;
            float _RimPower;
            float _RimIntensity;
            float _Style;
            float4 _SunDir;
            float _SpinSpeed;
            float _UnlitMap;

            float hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float noise3D(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);

                float n000 = hash31(i + float3(0, 0, 0));
                float n100 = hash31(i + float3(1, 0, 0));
                float n010 = hash31(i + float3(0, 1, 0));
                float n110 = hash31(i + float3(1, 1, 0));
                float n001 = hash31(i + float3(0, 0, 1));
                float n101 = hash31(i + float3(1, 0, 1));
                float n011 = hash31(i + float3(0, 1, 1));
                float n111 = hash31(i + float3(1, 1, 1));

                float nx00 = lerp(n000, n100, f.x);
                float nx10 = lerp(n010, n110, f.x);
                float nx01 = lerp(n001, n101, f.x);
                float nx11 = lerp(n011, n111, f.x);

                float nxy0 = lerp(nx00, nx10, f.y);
                float nxy1 = lerp(nx01, nx11, f.y);
                return lerp(nxy0, nxy1, f.z);
            }

            float fbm(float3 p)
            {
                float v = 0.0;
                float amp = 0.5;
                for (int i = 0; i < 4; i++)
                {
                    v += amp * noise3D(p);
                    p *= 2.05;
                    amp *= 0.5;
                }
                return v;
            }

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.objPos = normalize(v.vertex.xyz);
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                float3 worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.viewDir = normalize(_WorldSpaceCameraPos - worldPos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 p = normalize(i.objPos);
                float3 N = normalize(i.worldNormal);
                float3 V = normalize(i.viewDir);
                float3 L = normalize(_SunDir.xyz);

                float ndotl = dot(N, L);
                float diffuse = saturate(ndotl * 0.92 + 0.16);
                float fresnel = pow(1.0 - saturate(dot(N, V)), _RimPower);
                float t = _Time.y * _SpinSpeed;

                float3 albedo = _BaseColor.rgb;

                if (_Style < 0.5)
                {
                    // 0: SOL / ESTRELLA (plasma solar brillante animado)
                    float plasma = fbm(p * 4.5 + float3(t, -t * 0.6, t * 0.4));
                    float hotspots = smoothstep(0.55, 0.92, plasma);
                    float3 col = lerp(_SecondaryColor.rgb, _BaseColor.rgb, plasma);
                    col += float3(1.0, 0.95, 0.72) * hotspots * 0.65;
                    col += _RimColor.rgb * fresnel * _RimIntensity;
                    return fixed4(col, 1.0);
                }
                else if (_Style < 1.5)
                {
                    // 1: TIERRA (océanos, continentes, casquetes polares, nubes y atmósfera Fresnel)
                    float continents = fbm(p * 3.4 + float3(1.3, 0.4, 2.1));
                    float landMask = smoothstep(0.49, 0.56, continents);
                    float3 landCol = lerp(_SecondaryColor.rgb, float3(0.46, 0.42, 0.28), smoothstep(0.56, 0.78, continents));
                    albedo = lerp(_BaseColor.rgb, landCol, landMask);

                    // Casquetes polares
                    float polar = smoothstep(0.82, 0.93, abs(p.y));
                    albedo = lerp(albedo, float3(0.92, 0.95, 0.98), polar);

                    // Nubes suaves
                    float clouds = smoothstep(0.54, 0.76, fbm(p * 4.8 + float3(t * 0.5, 0.0, -t * 0.25)));
                    albedo = lerp(albedo, float3(0.96, 0.98, 1.0), clouds * 0.68);
                }
                else if (_Style < 2.5)
                {
                    // 2: ROCOSO / LUNA / MERCURIO (regolito y cráteres procedurales)
                    float maria = fbm(p * 2.8);
                    float craters = noise3D(p * 11.0) * 0.5 + noise3D(p * 22.0) * 0.5;
                    float craterRim = smoothstep(0.58, 0.76, craters);
                    albedo = lerp(_SecondaryColor.rgb, _BaseColor.rgb, maria);
                    albedo = lerp(albedo, albedo * 1.28, craterRim * 0.45);
                }
                else if (_Style < 3.5)
                {
                    // 3: MARTE / VENUS (terreno oxidado + casquetes polares)
                    float terrain = fbm(p * 3.8 + float3(0.7, 1.2, 0.3));
                    albedo = lerp(_SecondaryColor.rgb, _BaseColor.rgb, terrain);
                    float iceCap = smoothstep(0.86, 0.95, abs(p.y));
                    albedo = lerp(albedo, float3(0.92, 0.90, 0.88), iceCap * 0.8);
                }
                else if (_Style < 4.5)
                {
                    // 4: GIGANTE GASEOSO (bandas zonales fluidas y turbulencia)
                    float turb = fbm(p * 4.2 + float3(t * 0.4, 0.0, 0.0)) * 0.18;
                    float bands = 0.5 + 0.5 * sin((p.y + turb) * 18.0);
                    float fineBands = 0.5 + 0.5 * cos((p.y - turb * 0.7) * 38.0);
                    albedo = lerp(_BaseColor.rgb, _SecondaryColor.rgb, bands * 0.75 + fineBands * 0.25);
                }
                else
                {
                    // 5: AGUJERO NEGRO / PÚLSAR / GALAXIA (horizonte oscuro + anillo de fotones)
                    float core = smoothstep(0.28, 0.75, fresnel);
                    float swirl = fbm(p * 5.0 + float3(t * 1.5, t, 0.0));
                    float3 col = lerp(float3(0.01, 0.01, 0.02), _RimColor.rgb * (0.8 + 0.6 * swirl), core);
                    return fixed4(col, 1.0);
                }

                float3 lit;
                if (_UnlitMap > 0.5)
                {
                    // Modo Mapa 2D: planeta completamente visible y nítido sin sombras negras, con volumen esférico suave
                    float softDepth = 0.76 + 0.24 * saturate(dot(N, V));
                    lit = albedo * softDepth + _RimColor.rgb * fresnel * (_RimIntensity * 0.55);
                }
                else
                {
                    // Modo 3D: iluminación solar direccional física real con fases día/noche y eclipse
                    float sunPhase = smoothstep(-0.18, 0.35, ndotl);
                    float dayDiffuse = lerp(0.03, 1.05, sunPhase);
                    lit = albedo * dayDiffuse;
                    // Halo atmosférico Fresnel iluminado por el Sol (y tenue anillo en contraluz/eclipse)
                    float rimLight = lerp(0.35, 1.15, saturate(ndotl + 0.5));
                    lit += _RimColor.rgb * fresnel * _RimIntensity * rimLight;
                }
                return fixed4(lit, 1.0);
            }
            ENDCG
        }
    }
    Fallback "Universal Render Pipeline/Unlit"
}
