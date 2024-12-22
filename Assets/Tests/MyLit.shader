Shader "Test/MyLit"
{
    Properties
    {
        [Header(Surface options)]
        [MainColor] _ColorTint("Tint", Color) = (1,1,1,1) // [MainColor] allows the use of material.color in c#
        [MainTexture] _ColorMap("Color", 2D) = "white" {}
    }

    // Subshaders allow for diffrent behavior and options for diffrent piplines and platforms
    SubShader
    {
        // These tags are shared by all passes in this sub shader
        //Tags {"RenderPipeline" = "UniversalPipeline"}

        // Shaders can have several passes which are used to render diffrent data about thr material
        // Each pass has it's own vertex and fragment function and shader variant keywords
        Pass
        {
            Name "ForwardBase" // For debugging
            Tags {"LightMode" = "ForwardBase"} // Pass specific tags
            // "UniversalForward" tells Unity this is the main lighting pass of this shader

            HLSLPROGRAM // Begin HLSL code
                #pragma vertex Vertex
                #pragma fragment Fragment 
                #include "MyLitForwardBasePass.hlsl"
            ENDHLSL
        }
    }
}