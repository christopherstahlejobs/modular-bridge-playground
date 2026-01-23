Shader "BridgeSystem/InstancedPart_OpaquePlus"
{
    Properties
    {
        _MainTex ("Albedo (RGB)", 2D) = "white" {}
        _Color ("Color", Color) = (1,1,1,1)
        _MetallicMap ("Metallic (R) Smoothness (A)", 2D) = "black" {}
        _NormalMap ("Normal Map", 2D) = "bump" {}
        _EmissionMap ("Emission", 2D) = "black" {}
        _EmissionColor ("Emission Color", Color) = (0,0,0,1)
        _Smoothness ("Smoothness", Range(0,1)) = 1.0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="AlphaTest" }
        LOD 100
        
        ZWrite On
        Cull Back
        
        //-- Allows the Opaque queue to handle semi-transparent pixels using MSAA.
        AlphaToMask On

        Pass
        {
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fwdadd_fullshadows

            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "UnityLightingCommon.cginc"
            #include "AutoLight.cginc"
            #define UNITY_INDIRECT_DRAW_ARGS IndirectDrawIndexedArgs
            #include "UnityIndirect.cginc"

            struct BridgeSegment {
                int partType;
                float localPosition;
                float length;
                float pivotOffset;
                float4x4 bridgeMatrix;
                float alpha;
            };

            StructuredBuffer<BridgeSegment> OutputBuffer;

            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Color)
                UNITY_DEFINE_INSTANCED_PROP(int, _TargetPartType)
            UNITY_INSTANCING_BUFFER_END(Props)

            struct appdata {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f {
                float2 uv : TEXCOORD0;
                float4 vertex : SV_POSITION;
                float alpha : TEXCOORD1;
                float3 worldPos : TEXCOORD2;
                float3 worldNormal : TEXCOORD3;
                float3 worldTangent : TEXCOORD4;
                float3 worldBinormal : TEXCOORD5;
                SHADOW_COORDS(6)
            };

            sampler2D _MainTex;
            sampler2D _MetallicMap;
            sampler2D _NormalMap;
            sampler2D _EmissionMap;
            float4 _EmissionColor;
            float _Smoothness;

            v2f vert (appdata v, uint svInstanceID : SV_InstanceID)
            {
                InitIndirectDrawArgs(0);
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);

                uint instanceID = GetIndirectInstanceID(svInstanceID);
                BridgeSegment data = OutputBuffer[instanceID];
                int targetType = UNITY_ACCESS_INSTANCED_PROP(Props, _TargetPartType);
                
                float scale = (data.partType == targetType) ? 1.0 : 0.0;

                float4 pos = v.vertex;
                pos.x += data.localPosition;
                pos.xyz *= scale;

                float4x4 modifiedMatrix = data.bridgeMatrix;
                float3 localOffset = mul((float3x3)data.bridgeMatrix, float3(data.localPosition, 0, 0)) * scale;
                modifiedMatrix._14_24_34 += localOffset;
                modifiedMatrix._11_22_33 *= scale;
                modifiedMatrix._12_22_32 *= scale;
                modifiedMatrix._13_23_33 *= scale;

                unity_ObjectToWorld = modifiedMatrix;

                float4 worldPos = mul(data.bridgeMatrix, pos);
                o.vertex = mul(UNITY_MATRIX_VP, worldPos);
                o.worldPos = worldPos.xyz;
                
                float3 worldNormal = normalize(mul((float3x3)data.bridgeMatrix, v.normal));
                float3 worldTangent = normalize(mul((float3x3)data.bridgeMatrix, v.tangent.xyz));
                float3 worldBinormal = cross(worldNormal, worldTangent) * v.tangent.w;
                
                o.worldNormal = worldNormal;
                o.worldTangent = worldTangent;
                o.worldBinormal = worldBinormal;
                
                o.uv = v.uv;
                o.alpha = data.alpha;
                TRANSFER_SHADOW(o)
                return o;
            }

            fixed4 frag (v2f i) : SV_Target {
                float4 albedo = tex2D(_MainTex, i.uv) * UNITY_ACCESS_INSTANCED_PROP(Props, _Color);
                float4 metallicSmoothness = tex2D(_MetallicMap, i.uv);
                float3 normalMap = UnpackNormal(tex2D(_NormalMap, i.uv));
                float4 emission = tex2D(_EmissionMap, i.uv) * _EmissionColor;
                
                float metallic = metallicSmoothness.r;
                float smoothness = metallicSmoothness.a * _Smoothness;
                
                float3x3 TBN = float3x3(i.worldTangent, i.worldBinormal, i.worldNormal);
                float3 worldNormal = normalize(mul(normalMap, TBN));
                
                float3 viewDir = normalize(_WorldSpaceCameraPos - i.worldPos);
                float3 lightDir = normalize(_WorldSpaceLightPos0.xyz);
                float3 halfDir = normalize(lightDir + viewDir);
                
                float NdotL = saturate(dot(worldNormal, lightDir));
                float NdotH = saturate(dot(worldNormal, halfDir));
                float NdotV = saturate(dot(worldNormal, viewDir));
                
                float3 ambient = ShadeSH9(float4(worldNormal, 1.0));
                
                UNITY_LIGHT_ATTENUATION(atten, i, i.worldPos);
                
                float3 diffuse = NdotL * _LightColor0.rgb * atten;
                
                float roughness = 1.0 - smoothness;
                float specularPower = exp2(11.0 - 10.0 * smoothness);
                float specular = pow(NdotH, specularPower) * (smoothness + 0.5);
                
                float3 specularColor = lerp(0.04, albedo.rgb, metallic);
                float3 specularTerm = specular * specularColor * _LightColor0.rgb;
                
                float3 finalColor = albedo.rgb * (ambient + diffuse * (1.0 - metallic)) + specularTerm * NdotL;
                finalColor += emission.rgb * emission.a;
                
                float4 col = float4(finalColor, albedo.a);
                
                //-- Set the alpha. Hardware AlphaToMask will handle the rest.
                col.a = i.alpha;
                
                return col;
            }
            ENDCG
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            Cull Back

            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vertShadow
            #pragma fragment fragShadow
            #pragma multi_compile_instancing
            #pragma multi_compile_shadowcaster

            #include "UnityCG.cginc"
            #define UNITY_INDIRECT_DRAW_ARGS IndirectDrawIndexedArgs
            #include "UnityIndirect.cginc"

            struct BridgeSegment {
                int partType;
                float localPosition;
                float length;
                float pivotOffset;
                float4x4 bridgeMatrix;
                float alpha;
            };

            StructuredBuffer<BridgeSegment> OutputBuffer;

            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(int, _TargetPartType)
            UNITY_INSTANCING_BUFFER_END(Props)

            struct appdataShadow {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2fShadow {
                V2F_SHADOW_CASTER;
                float2 uv : TEXCOORD1;
                float alpha : TEXCOORD2;
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;

            v2fShadow vertShadow (appdataShadow v, uint svInstanceID : SV_InstanceID)
            {
                InitIndirectDrawArgs(0);
                uint instanceID = GetIndirectInstanceID(svInstanceID);
                BridgeSegment data = OutputBuffer[instanceID];
                int targetType = UNITY_ACCESS_INSTANCED_PROP(Props, _TargetPartType);
                
                float scale = (data.partType == targetType) ? 1.0 : 0.0;

                float4 pos = v.vertex;
                pos.x += data.localPosition;
                pos.xyz *= scale;

                float4 worldPos = mul(data.bridgeMatrix, pos);
                v.vertex = worldPos;
                
                v2fShadow o;
                UNITY_SETUP_INSTANCE_ID(v);
                
                o.pos = mul(UNITY_MATRIX_VP, worldPos);
                
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.alpha = data.alpha;
                return o;
            }

            fixed4 fragShadow (v2fShadow i) : SV_Target
            {
                fixed4 albedo = tex2D(_MainTex, i.uv);
                float finalAlpha = albedo.a * i.alpha;
                clip(finalAlpha - 0.5);
                
                if (i.alpha < 0.99)
                {
                    discard;
                }
                
                SHADOW_CASTER_FRAGMENT(i)
            }
            ENDCG
        }
    }
}