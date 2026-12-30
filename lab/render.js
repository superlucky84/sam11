"use strict";
function renderer(canvas) {
  const gl = canvas.getContext("webgl2", {alpha:false, antialias:false});
  if (!gl) throw Error("WebGL 2를 사용할 수 없습니다. 브라우저의 하드웨어 가속 설정을 확인하세요.");
  const program = gl.createProgram();
  function attach(type, source) {
    const shader = gl.createShader(type);
    gl.shaderSource(shader, source);
    gl.compileShader(shader);
    if (!gl.getShaderParameter(shader, gl.COMPILE_STATUS)) throw Error(gl.getShaderInfoLog(shader));
    gl.attachShader(program, shader);
    gl.deleteShader(shader);
  }
  attach(gl.VERTEX_SHADER, `#version 300 es
    out vec2 uv;
    void main() {
      vec2 p = vec2((gl_VertexID << 1) & 2, gl_VertexID & 2);
      uv = vec2(p.x, 1.0-p.y);
      gl_Position = vec4(p*2.0-1.0,0,1);
    }`);
  attach(gl.FRAGMENT_SHADER, `#version 300 es
    precision highp float;
    uniform highp sampler2D frame;
    uniform vec3 adjust;
    uniform float split;
    in vec2 uv;
    out vec4 pixel;
    void main() {
      vec3 c = texture(frame,uv).rgb;
      if (uv.x < split) { pixel = vec4(c,1); return; }
      vec2 d = 1.0 / vec2(textureSize(frame,0));
      vec3 original = c;
      vec3 avg = (texture(frame,uv+vec2(d.x,0)).rgb + texture(frame,uv-vec2(d.x,0)).rgb
                + texture(frame,uv+vec2(0,d.y)).rgb + texture(frame,uv-vec2(0,d.y)).rgb)*0.25;
      // Bound the high-frequency boost to protect fine lettering.
      c += adjust.x * clamp(c-avg,vec3(-0.075),vec3(0.075));
      c = (c-0.5)*adjust.y+0.5;
      float y = dot(c,vec3(0.2126,0.7152,0.0722));
      vec3 delta = mix(vec3(y),c,adjust.z) - original;
      // Keep fine white and black strokes distinct after 8-bit rounding.
      vec3 code = floor(original * 255.0 + 0.5) / 255.0;
      vec3 bounded = clamp(original + delta, 0.55*code, 0.45+0.55*code);
      pixel = vec4(floor(bounded*255.0+0.5)/255.0,1);
    }`);
  gl.linkProgram(program);
  if (!gl.getProgramParameter(program, gl.LINK_STATUS)) throw Error(gl.getProgramInfoLog(program));
  gl.useProgram(program);
  const adjust = gl.getUniformLocation(program,"adjust");
  const split = gl.getUniformLocation(program,"split");
  gl.bindTexture(gl.TEXTURE_2D,gl.createTexture());
  for (const axis of [gl.TEXTURE_WRAP_S,gl.TEXTURE_WRAP_T])
    gl.texParameteri(gl.TEXTURE_2D,axis,gl.CLAMP_TO_EDGE);
  gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MIN_FILTER,gl.LINEAR);
  const limit = gl.getParameter(gl.MAX_TEXTURE_SIZE);
  const viewport = gl.getParameter(gl.MAX_VIEWPORT_DIMS);
  let w,h;
  return {
    upload(source) {
      const width = source.videoWidth || source.width, height = source.videoHeight || source.height;
      if (!width || !height || Math.max(width,height)>limit || width*height>33554432)
        throw Error("입력 크기가 너무 큽니다. 해상도를 낮춰 주세요.");
      gl.texImage2D(gl.TEXTURE_2D,0,gl.RGBA,gl.RGBA,gl.UNSIGNED_BYTE,source);
      if (gl.getError() !== gl.NO_ERROR) throw Error("GPU에 화면을 올리지 못했습니다.");
      w=width; h=height;
    },
    draw(settings, boundary) {
      const scale = Math.min(settings.scale, Math.sqrt(8294400/(w*h)), viewport[0]/w,viewport[1]/h,limit/w,limit/h);
      const width=Math.max(1,Math.floor(w*scale)), height=Math.max(1,Math.floor(h*scale));
      if (canvas.width!==width || canvas.height!==height) {
        canvas.width=width; canvas.height=height;
      }
      gl.viewport(0,0,width,height);
      gl.uniform3f(adjust,settings.sharp/100,1+settings.contrast/100,1+settings.color/100);
      gl.uniform1f(split,boundary);
      gl.drawArrays(gl.TRIANGLES,0,3);
      return w+" × "+h+"  →  "+width+" × "+height;
    }
  };
}
