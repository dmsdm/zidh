// Простой неосвещаемый спрайт: текстура, умноженная на цвет-оттенок.
// Лежит в Resources, чтобы шейдер всегда попадал в сборку.
Shader "Zombies/Sprite" {
    Properties {
        _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
    }
    SubShader {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Lighting Off
        ZWrite Off
        Cull Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass {
            SetTexture [_MainTex] {
                ConstantColor [_Color]
                Combine texture * constant
            }
        }
    }
}
