// The paint of the turning menu (Runtime/Game/Menu/World/MenuWorldPaint.cs), from pictures to textures without passing through the
// game's memory. A .paint file (tools/art/menuworld/pack.py) holds one picture as JPEG strips, what is cut out of it as grey PNG, and data
// as gzip. The browser unpacks a strip on its own threads; it goes to the card as it is; there one small shader packs every 4 x 4 texels
// into a BC7 block (mode 6: one line of colour with sixteen steps), and the blocks come back through a buffer that is only read once the
// card says it is done, so nobody waits for anybody. One step a frame, a few megabytes at most: the title page never stumbles. While the
// title's paper still covers everything and waits for this (turn.js), as many steps as fit, and more pieces unpacked ahead.
// Where a card has no BC7 the picture goes up as it is.
mergeInto(LibraryManager.library, {
  $OchrePaint: {
    PIECE: 2097152,                                      // bytes of blocks in one step
    jobs: [], hurry: false, did: false,
    VS: '#version 300 es\nvoid main(){vec2 p=vec2((gl_VertexID<<1)&2,gl_VertexID&2);gl_Position=vec4(p*2.-1.,0.,1.);}',
    // S: size of this level, which level; O: the first row of blocks; A: whether the fourth channel counts too; M: it is only a mark there, and the colour is seen everywhere
    PACK: ['#version 300 es', 'precision highp float;precision highp int;precision highp sampler2D;',
      'uniform sampler2D T;uniform ivec3 S;uniform int O;uniform float A,M;layout(location=0) out uvec4 o;',
      'vec4 p[16];int I[16];float u[16];',                // the sixteen texels, their steps, and how much each one's colour is seen
      'float W(int i){return float((i*64+7)/15);}',
      'vec4 near7(vec4 e,out vec4 q,out float b){vec4 q0=clamp(floor(e*.5+.5),0.,127.),q1=clamp(floor((e-1.)*.5+.5),0.,127.),v0=q0*2.,v1=q1*2.+1.,k=vec4(1.,1.,1.,A);vec4 d0=(v0-e)*k,d1=(v1-e)*k;if(dot(d0,d0)<dot(d1,d1)&&!(A>.5&&e.a>254.5)){q=q0;b=0.;return v0;}q=q1;b=1.;return v1;}',
      'float fit(vec4 a,vec4 b,out vec4 qa,out vec4 qb,out vec2 pb,inout int J[16]){vec4 va=near7(a,qa,pb.x),vb=near7(b,qb,pb.y);float s=0.;for(int i=0;i<16;i++){vec4 k=vec4(vec3(u[i]),A),d=(vb-va)*k;float t=clamp(dot((p[i]-va)*k,d)/max(dot(d,d),1e-4),0.,1.);int j=int(t*15.+.5);vec4 c=floor((va*(64.-W(j))+vb*W(j)+32.)/64.),e=(c-p[i])*k;J[i]=j;s+=dot(e,e);}return s;}',
      // a block whose edge and whose colour go different ways: colour and edge in four steps each, apart (mode 5)
      'float q4(int i){return i==0?0.:i==1?21.:i==2?43.:64.;}',
      'float five(out uvec4 z){vec3 m=vec3(0.),lo=vec3(999.),hi=vec3(-1.);float w=0.,l0=999.,l1=-1.;for(int i=0;i<16;i++){m+=p[i].rgb*u[i];w+=u[i];l0=min(l0,p[i].a);l1=max(l1,p[i].a);}m/=max(w,1e-3);',
      'mat3 C=mat3(0.);for(int i=0;i<16;i++){vec3 d=(p[i].rgb-m)*u[i];C+=outerProduct(d,d);}vec3 a=vec3(.577);for(int n=0;n<6;n++){vec3 b=C*a;float l=length(b);if(l<1e-6)break;a=b/l;}',
      'float t0=0.,t1=0.;for(int i=0;i<16;i++)if(u[i]>.02){float t=dot(p[i].rgb-m,a);t0=min(t0,t);t1=max(t1,t);}',
      'vec3 e0=clamp(floor((m+a*t0)*127./255.+.5),0.,127.),e1=clamp(floor((m+a*t1)*127./255.+.5),0.,127.),v0=e0*2.+floor(e0/64.),v1=e1*2.+floor(e1/64.);int P[16],Q[16];float s=0.;',
      'for(int i=0;i<16;i++){float b=1e9,c=1e9;for(int j=0;j<4;j++){vec3 d=(floor((v0*(64.-q4(j))+v1*q4(j)+32.)/64.)-p[i].rgb)*u[i];float e=dot(d,d);if(e<b){b=e;P[i]=j;}float f=floor((l0*(64.-q4(j))+l1*q4(j)+32.)/64.)-p[i].a;f*=f;if(f<c){c=f;Q[i]=j;}}s+=b+c;}',
      'if(P[0]>1){vec3 x=e0;e0=e1;e1=x;for(int i=0;i<16;i++)P[i]=3-P[i];}if(Q[0]>1){float x=l0;l0=l1;l1=x;for(int i=0;i<16;i++)Q[i]=3-Q[i];}uvec3 r=uvec3(e0),g=uvec3(e1);uint h=uint(l0),k=uint(l1);',
      'z=uvec4(32u|r.r<<8|g.r<<15|r.g<<22|(g.g&7u)<<29,g.g>>3|r.b<<4|g.b<<11|h<<18|(k&63u)<<26,k>>6|uint(P[0])<<2|(uint(P[15])&1u)<<31,uint(P[15])>>1|uint(Q[0])<<1);for(int i=1;i<16;i++){if(i<15)z.z|=uint(P[i])<<(1+2*i);z.w|=uint(Q[i])<<(2*i);}return s;}',
      'void main(){ivec2 at=(ivec2(gl_FragCoord.xy)+ivec2(0,O))*4;vec4 m=vec4(0.),lo=vec4(999.),hi=vec4(-1.),k=vec4(1.,1.,1.,A);vec4 see=vec4(0.);',
      'for(int i=0;i<16;i++){vec4 x=texelFetch(T,min(at+ivec2(i&3,i>>2),S.xy-1),S.z);x.rgb=mix(x.rgb*12.92,1.055*pow(max(x.rgb,1e-6),vec3(1./2.4))-.055,step(.0031308,x.rgb));p[i]=floor(x*255.+.5);u[i]=A>.5&&M<.5?p[i].a/255.:1.;see+=vec4(p[i].rgb*u[i],u[i]);}',
      'if(A>.5&&M<.5&&see.a>.01)for(int i=0;i<16;i++)if(p[i].a<.5)p[i].rgb=floor(see.rgb/see.a+.5);',    // the colour of what is cut away is nobody's business
      'for(int i=0;i<16;i++){m+=p[i];lo=min(lo,p[i]);hi=max(hi,p[i]);}m/=16.;',
      'mat4 C=mat4(0.);for(int i=0;i<16;i++){vec4 d=(p[i]-m)*k;C+=outerProduct(d,d);}',
      'vec4 a=(hi-lo)*k;{vec4 r=C[0];float w=C[0][0];if(C[1][1]>w){w=C[1][1];r=C[1];}if(C[2][2]>w){w=C[2][2];r=C[2];}if(C[3][3]>w){r=C[3];}if(dot(r,r)>1e-3)a=r;}',
      'for(int i=0;i<6;i++){vec4 b=C*a;float l=max(max(abs(b.x),abs(b.y)),max(abs(b.z),abs(b.w)));if(l<1e-6)break;a=b/l;}',
      'float n=dot(a,a);a=n>1e-9?a/sqrt(n):vec4(.577,.577,.577,0.);float t0=1e9,t1=-1e9;for(int i=0;i<16;i++){float t=dot((p[i]-m)*k,a);t0=min(t0,t);t1=max(t1,t);}',
      'vec4 e0=clamp(m+a*t0,0.,255.),e1=clamp(m+a*t1,0.,255.),q0,q1,r0,r1;vec2 b0,b1;int J[16];float best=fit(e0,e1,q0,q1,b0,I);',
      'for(int n=0;n<3;n++){float aa=0.,ab=0.,bb=0.;vec4 X=vec4(0.),Y=vec4(0.);for(int i=0;i<16;i++){float w=W(n==0?I[i]:J[i])/64.,v=1.-w;aa+=v*v;ab+=v*w;bb+=w*w;X+=v*p[i];Y+=w*p[i];}float D=aa*bb-ab*ab;if(D<1e-4)break;e0=clamp((bb*X-ab*Y)/D,0.,255.);e1=clamp((aa*Y-ab*X)/D,0.,255.);float s=fit(e0,e1,r0,r1,b1,J);if(s<best){best=s;q0=r0;q1=r1;b0=b1;I=J;}}',
      'if(A>.5&&best>64.){uvec4 z;if(five(z)<best){o=z;return;}}',
      'if(I[0]>7){vec4 q=q0;q0=q1;q1=q;b0=b0.yx;for(int i=0;i<16;i++)I[i]=15-I[i];}',
      'uvec4 e=uvec4(q0),v=uvec4(q1);uvec2 z=uvec2(b0);',
      'o.x=64u|e.r<<7|v.r<<14|e.g<<21|(v.g&15u)<<28;o.y=v.g>>4|e.b<<3|v.b<<10|e.a<<17|v.a<<24|z.x<<31;',
      'o.z=z.y|uint(I[0])<<1|uint(I[1])<<4|uint(I[2])<<8|uint(I[3])<<12|uint(I[4])<<16|uint(I[5])<<20|uint(I[6])<<24|uint(I[7])<<28;',
      'o.w=uint(I[8])|uint(I[9])<<4|uint(I[10])<<8|uint(I[11])<<12|uint(I[12])<<16|uint(I[13])<<20|uint(I[14])<<24|uint(I[15])<<28;}'].join('\n'),
    // what is cut out goes into the picture's fourth channel
    CUT: '#version 300 es\nprecision highp float;uniform sampler2D T;uniform ivec2 P;layout(location=0) out vec4 o;void main(){o=vec4(0.,0.,0.,texelFetch(T,ivec2(gl_FragCoord.xy)-P,0).r);}',

    // the tools, once for a context
    kit: function () {
      var g = GLctx; if (this.k && this.k.g === g) return this.k;
      var s = function (t, x) { var h = g.createShader(t); g.shaderSource(h, x); g.compileShader(h); return h; };
      var program = function (vs, fs) { var p = g.createProgram(); g.attachShader(p, s(g.VERTEX_SHADER, vs)); g.attachShader(p, s(g.FRAGMENT_SHADER, fs)); g.linkProgram(p); if (!g.getProgramParameter(p, g.LINK_STATUS)) throw new Error('paint shader: ' + g.getProgramInfoLog(p)); return p; };
      var p = program(this.VS, this.PACK), c = program(this.VS, this.CUT);
      return this.k = { g: g, p: p, T: g.getUniformLocation(p, 'T'), S: g.getUniformLocation(p, 'S'), O: g.getUniformLocation(p, 'O'), A: g.getUniformLocation(p, 'A'), M: g.getUniformLocation(p, 'M'), c: c, cT: g.getUniformLocation(c, 'T'), cP: g.getUniformLocation(c, 'P'), f: g.createFramebuffer(), v: g.createVertexArray(), bc: g.getExtension('EXT_texture_compression_bptc'), size: g.getParameter(g.MAX_TEXTURE_SIZE), tall: Math.max(g.canvas.height, screen.height * (window.devicePixelRatio || 1)) > 1200 };
    },
    // everything of the card's state that is touched here is put back as it was
    hold: function (g) {
      var u = g.getParameter(g.ACTIVE_TEXTURE); g.activeTexture(g.TEXTURE0);
      var q = { u: u, t: g.getParameter(g.TEXTURE_BINDING_2D), c: g.getParameter(g.TEXTURE_BINDING_CUBE_MAP), a: g.getParameter(g.TEXTURE_BINDING_2D_ARRAY), sm: g.getParameter(g.SAMPLER_BINDING), p: g.getParameter(g.CURRENT_PROGRAM), v: g.getParameter(g.VERTEX_ARRAY_BINDING), d: g.getParameter(g.DRAW_FRAMEBUFFER_BINDING), r: g.getParameter(g.READ_FRAMEBUFFER_BINDING), pk: g.getParameter(g.PIXEL_PACK_BUFFER_BINDING), up: g.getParameter(g.PIXEL_UNPACK_BUFFER_BINDING), w: g.getParameter(g.VIEWPORT), m: g.getParameter(g.COLOR_WRITEMASK), s: [], i: [] };
      var off = [g.BLEND, g.DEPTH_TEST, g.SCISSOR_TEST, g.CULL_FACE, g.STENCIL_TEST, g.RASTERIZER_DISCARD, g.SAMPLE_ALPHA_TO_COVERAGE], n, e;
      for (n = 0; n < off.length; n++) if (g.isEnabled(off[n])) { q.s.push(off[n]); g.disable(off[n]); }
      var set = [g.UNPACK_FLIP_Y_WEBGL, false, g.UNPACK_PREMULTIPLY_ALPHA_WEBGL, false, g.UNPACK_COLORSPACE_CONVERSION_WEBGL, g.NONE, g.UNPACK_ALIGNMENT, 1, g.UNPACK_ROW_LENGTH, 0, g.UNPACK_IMAGE_HEIGHT, 0, g.UNPACK_SKIP_ROWS, 0, g.UNPACK_SKIP_PIXELS, 0, g.UNPACK_SKIP_IMAGES, 0, g.PACK_ALIGNMENT, 4, g.PACK_ROW_LENGTH, 0, g.PACK_SKIP_ROWS, 0, g.PACK_SKIP_PIXELS, 0];
      for (n = 0; n < set.length; n += 2) { e = g.getParameter(set[n]); if (e !== set[n + 1]) { q.i.push(set[n], e); g.pixelStorei(set[n], set[n + 1]); } }
      g.bindSampler(0, null); g.bindBuffer(g.PIXEL_PACK_BUFFER, null); g.bindBuffer(g.PIXEL_UNPACK_BUFFER, null); g.colorMask(true, true, true, true); return q;
    },
    back: function (g, q) {
      g.activeTexture(g.TEXTURE0); g.bindTexture(g.TEXTURE_2D, q.t); g.bindTexture(g.TEXTURE_CUBE_MAP, q.c); g.bindTexture(g.TEXTURE_2D_ARRAY, q.a); g.bindSampler(0, q.sm); g.activeTexture(q.u); g.useProgram(q.p); g.bindVertexArray(q.v); g.bindFramebuffer(g.DRAW_FRAMEBUFFER, q.d); g.bindFramebuffer(g.READ_FRAMEBUFFER, q.r); g.bindBuffer(g.PIXEL_PACK_BUFFER, q.pk); g.bindBuffer(g.PIXEL_UNPACK_BUFFER, q.up);
      g.viewport(q.w[0], q.w[1], q.w[2], q.w[3]); g.colorMask(q.m[0], q.m[1], q.m[2], q.m[3]); for (var n = 0; n < q.s.length; n++) g.enable(q.s[n]); for (n = 0; n < q.i.length; n += 2) g.pixelStorei(q.i[n], q.i[n + 1]);
    },

    // How many rows of blocks are drawn at once: as many as fit in one step at a part's full size, and its smaller sizes take no more, for
    // the texture they are drawn into is made for that many.
    rows: function (p) { return Math.min(p.h + 3 >> 2, Math.max(1, Math.floor(this.PIECE / ((p.w + 3 >> 2) * 16)))); },

    // A whole file, over a line that may stall or break off: after three quarters of a minute without a byte, or when the line breaks, it is asked for again,
    // each time a little later, seven times in all. An answer that says it is not there is believed at once.
    get: function (url) {
      return new Promise(function (done, fail) {
        var tries = 0;
        (function ask() {
          var stop = new AbortController(), late = 0, wake = function () { clearTimeout(late); late = setTimeout(function () { stop.abort(new Error('nothing came for 45 s')); }, 45000); }; wake();
          fetch(url, { priority: 'low', signal: stop.signal, cache: tries ? 'reload' : 'default' }).then(function (r) {
            if (!r.ok) { var e = new Error('answer ' + r.status); e.final = r.status < 500 && r.status !== 408 && r.status !== 429; throw e; }
            var whole = r.headers.get('content-encoding') ? 0 : +r.headers.get('content-length');
            return new Response(r.body.pipeThrough(new TransformStream({ transform: function (x, to) { wake(); to.enqueue(x); } }))).arrayBuffer().then(function (b) { if (whole && b.byteLength !== whole) throw new Error(b.byteLength + ' of ' + whole + ' bytes'); return b; });
          }).then(function (b) { clearTimeout(late); done(b); }, function (e) { clearTimeout(late); if (e && e.final || ++tries > 6) fail(e); else setTimeout(ask, Math.min(30000, 1000 << tries)); });
        })();
      });
    },
    // from the network to a list of things to do
    open: function (url) {
      var j = { url: url, state: 0, todo: null, at: 0, wait: [], tex: null, id: 0, id2: 0, own: [], w: 0, h: 0, sizes: 0 }, me = this; this.jobs.push(j);
      this.get(url).then(function (b) {
        var v = new DataView(b), n = b.byteLength > 8 && v.getUint32(0, true) === 0x544e504f ? v.getUint32(4, true) : 0; if (!n) throw new Error('not a paint file');
        j.head = JSON.parse(new TextDecoder().decode(new Uint8Array(b, 8, n))); j.data = b; j.from = 8 + n; me.plan(j);
      }).catch(function (e) { me.fail(j, e); });
      return this.jobs.length;
    },
    fail: function (j, e) { if (j.state < 0) return; j.state = -1; console.warn('Ochrebound: ' + j.url.split('?')[0].split('/').pop() + ' did not arrive (' + (e && e.message || e) + '); the pages open without the turn'); this.close(j); },
    piece: function (j, p) { return new Uint8Array(j.data, j.from + p[0], p[1]); },
    plan: function (j) {
      var h = j.head, todo = [], me = this, skip = 0; j.todo = todo;
      if (h.kind === 'depth') { h.parts.forEach(function (p) { todo.push({ k: 'depth', p: p }); }); this.look(j); return; }
      var k = this.kit(); while (Math.max(h.w, h.h) >> skip > (h.half && !k.tall ? 4096 : k.size)) skip++;      // a small screen, or a card that takes no page of this size, has it at half
      j.skip = skip; j.w = h.w >> skip; j.h = h.h >> skip; j.sizes = h.sizes - skip;
      h.parts.forEach(function (p) {
        var c = { p: p, cut: p.t.some(function (t) { return t.a; }) }; todo.push({ k: 'begin', c: c }); p.t.forEach(function (t) { todo.push({ k: 'lay', c: c, t: t }); });
        if (h.sizes > 1) todo.push({ k: 'sizes', c: c });
        if (h.form === 'bc7' && k.bc) {
          var some = [], sum = 0, flush = function () { if (some.length) todo.push({ k: 'pack', c: c, r: some, n: sum }); some = []; sum = 0; };
          for (var l = skip; l < h.sizes; l++) { var a = Math.max(1, p.w >> l) + 3 >> 2, b = Math.max(1, p.h >> l) + 3 >> 2, rows = me.rows(p); for (var y = 0; y < b; y += rows) { var m = Math.min(rows, b - y); if (sum + a * m * 16 > me.PIECE) flush(); some.push({ l: l, y: y, n: m, w: a, at: sum }); sum += a * m * 16; } }
          flush();
        } else for (var q = skip; q < h.sizes; q++) todo.push({ k: 'copy', c: c, l: q });
        todo.push({ k: 'end', c: c });
      });
      this.look(j);
    },
    // two pieces ahead are being unpacked (eight in a hurry)
    look: function (j) {
      var n = 0, me = this, most = this.hurry ? 8 : 2;
      for (var i = j.at; i < j.todo.length && n < most; i++) { (function (s) {
        if (s.k !== 'lay' && s.k !== 'depth') return; n++; if (s.on) return; s.on = true; var bad = function (e) { me.fail(j, e); };
        if (s.k === 'depth') { new Response(new Blob([me.piece(j, s.p.z)]).stream().pipeThrough(new DecompressionStream('gzip'))).arrayBuffer().then(function (b) { s.d = new Uint8Array(b); if (s.d.length !== s.p.w * s.p.h * s.p.n * 2) throw new Error('short data'); }).catch(bad); return; }
        var how = { premultiplyAlpha: 'none', colorSpaceConversion: 'none' }, one = function (p, type) { return createImageBitmap(new Blob([me.piece(j, p)], { type: type }), how); }, b0 = me.piece(j, s.t.c)[0];
        Promise.all([one(s.t.c, b0 === 0xff ? 'image/jpeg' : 'image/png'), s.t.a ? one(s.t.a, 'image/png') : null]).then(function (b) { if (j.state) { b.forEach(function (x) { if (x) x.close(); }); return; } s.b = b; }).catch(bad);
      })(j.todo[i]); }
    },
    make: function (g, target, form, sizes, w, h, layers) {
      var t = g.createTexture(); g.bindTexture(target, t); if (layers) g.texStorage3D(target, sizes, form, w, h, layers); else g.texStorage2D(target, sizes, form, w, h);
      if (g.getError() === g.OUT_OF_MEMORY) throw new Error('no room on the card'); var id = GL.getNewId(GL.textures); t.name = id; GL.textures[id] = t; return id;
    },
    // a stack of pictures is the game's own (it takes none from outside): here is its name, and the size it was made for
    into: function (id, what, name, w, h) { var j = this.jobs[id - 1]; if (!j) return; if (what) j.id2 = name; else j.id = name; j.own[what] = [w, h]; },
    fits: function (j, what, w, h) { var o = j.own[what]; if (o && (o[0] !== w || o[1] !== h)) throw new Error(w + ' x ' + h + ', and the game made room for ' + o.join(' x ')); },
    aim: function (g, h, l) { return h.kind === 'cube' ? [g.TEXTURE_CUBE_MAP, g.TEXTURE_CUBE_MAP_POSITIVE_X + l] : h.kind === 'array' ? [g.TEXTURE_2D_ARRAY, g.TEXTURE_2D_ARRAY] : [g.TEXTURE_2D, g.TEXTURE_2D]; },

    // 1 done, -1 it did not work out, 0 not yet: at most one piece of work goes to the card
    step: function (id) {
      var j = this.jobs[id - 1]; if (!j || j.state) return j ? j.state : -1; if (!j.todo) return 0;
      var g = GLctx, w = j.wait[0], s = j.todo[j.at], q;
      if (!s && !w) { this.close(j); return j.state = 1; }
      var due = w && g.getSyncParameter(w.f, g.SYNC_STATUS) === g.SIGNALED;
      if (!due) { if (!s || s.k === 'lay' && !s.b || s.k === 'depth' && !s.d || s.k === 'pack' && j.wait.length > (this.hurry ? 11 : 2) || s.k === 'end' && j.wait.length) return 0; }
      q = this.hold(g); this.did = true;
      try { if (due) { j.wait.shift(); this.take(g, j, w); } else { this[s.k](g, j, s); j.at++; this.look(j); } } catch (e) { this.fail(j, e); }
      this.back(g, q); return j.state;
    },
    begin: function (g, j, s) {
      var h = j.head, p = s.c.p, k = this.kit(), a = this.aim(g, h, p.l), layers = h.kind === 'array' ? h.layers : 0;
      this.fits(j, 0, j.w, j.h); if (!j.id) j.id = this.make(g, a[0], h.form === 'bc7' && k.bc ? k.bc.COMPRESSED_SRGB_ALPHA_BPTC_UNORM_EXT : h.form === 'r8' ? g.R8 : h.form === 'rgba8' ? g.RGBA8 : g.SRGB8_ALPHA8, j.sizes, j.w, j.h, layers);
      s.c.t = g.createTexture(); g.bindTexture(g.TEXTURE_2D, s.c.t); g.texStorage2D(g.TEXTURE_2D, h.sizes, h.form === 'rgba8' || h.form === 'r8' ? g.RGBA8 : g.SRGB8_ALPHA8, p.w, p.h); g.texParameteri(g.TEXTURE_2D, g.TEXTURE_MIN_FILTER, g.NEAREST_MIPMAP_NEAREST); g.texParameteri(g.TEXTURE_2D, g.TEXTURE_MAG_FILTER, g.NEAREST);
      if (h.form === 'bc7' && k.bc) { var W = p.w + 3 >> 2; s.c.d = g.createTexture(); g.bindTexture(g.TEXTURE_2D, s.c.d); g.texStorage2D(g.TEXTURE_2D, 1, g.RGBA32UI, W, this.rows(p)); }
    },
    lay: function (g, j, s) {
      var k = this.kit(), p = s.c.p, b = s.b; g.bindTexture(g.TEXTURE_2D, s.c.t); g.texSubImage2D(g.TEXTURE_2D, 0, 0, s.t.y, p.w, s.t.h, g.RGBA, g.UNSIGNED_BYTE, b[0]); b[0].close();
      if (b[1]) {
        var c = g.createTexture(); g.bindTexture(g.TEXTURE_2D, c); g.texStorage2D(g.TEXTURE_2D, 1, g.RGBA8, p.w, s.t.h); g.texParameteri(g.TEXTURE_2D, g.TEXTURE_MIN_FILTER, g.NEAREST); g.texParameteri(g.TEXTURE_2D, g.TEXTURE_MAG_FILTER, g.NEAREST); g.texSubImage2D(g.TEXTURE_2D, 0, 0, 0, p.w, s.t.h, g.RGBA, g.UNSIGNED_BYTE, b[1]); b[1].close();
        g.bindFramebuffer(g.FRAMEBUFFER, k.f); g.framebufferTexture2D(g.FRAMEBUFFER, g.COLOR_ATTACHMENT0, g.TEXTURE_2D, s.c.t, 0); g.viewport(0, s.t.y, p.w, s.t.h); g.colorMask(false, false, false, true); g.useProgram(k.c); g.bindVertexArray(k.v); g.uniform1i(k.cT, 0); g.uniform2i(k.cP, 0, s.t.y); g.drawArrays(g.TRIANGLES, 0, 3); g.colorMask(true, true, true, true);
        g.framebufferTexture2D(g.FRAMEBUFFER, g.COLOR_ATTACHMENT0, g.TEXTURE_2D, null, 0); g.deleteTexture(c);
      }
      s.b = null;
    },
    sizes: function (g, j, s) { g.bindTexture(g.TEXTURE_2D, s.c.t); g.generateMipmap(g.TEXTURE_2D); },
    pack: function (g, j, s) {
      var k = this.kit(), c = s.c, h = j.head, b = j.spare && j.spare.pop() || g.createBuffer(); g.bindFramebuffer(g.FRAMEBUFFER, k.f); g.framebufferTexture2D(g.FRAMEBUFFER, g.COLOR_ATTACHMENT0, g.TEXTURE_2D, c.d, 0); g.bindTexture(g.TEXTURE_2D, c.t);
      g.useProgram(k.p); g.bindVertexArray(k.v); g.uniform1i(k.T, 0); g.uniform1f(k.A, c.cut ? 1 : 0); g.uniform1f(k.M, h.mark ? 1 : 0); g.bindBuffer(g.PIXEL_PACK_BUFFER, b); g.bufferData(g.PIXEL_PACK_BUFFER, this.PIECE, g.STREAM_READ);
      for (var i = 0; i < s.r.length; i++) { var r = s.r[i]; g.viewport(0, 0, r.w, r.n); g.uniform3i(k.S, Math.max(1, c.p.w >> r.l), Math.max(1, c.p.h >> r.l), r.l); g.uniform1i(k.O, r.y); g.drawArrays(g.TRIANGLES, 0, 3); g.readPixels(0, 0, r.w, r.n, g.RGBA_INTEGER, g.UNSIGNED_INT, r.at); }
      g.framebufferTexture2D(g.FRAMEBUFFER, g.COLOR_ATTACHMENT0, g.TEXTURE_2D, null, 0); j.wait.push({ f: g.fenceSync(g.SYNC_GPU_COMMANDS_COMPLETE, 0), b: b, s: s }); g.flush();
    },
    // the blocks are ready: into the texture with them
    take: function (g, j, w) {
      var k = this.kit(), h = j.head, s = w.s, p = s.c.p, a = this.aim(g, h, p.l), F = k.bc.COMPRESSED_SRGB_ALPHA_BPTC_UNORM_EXT, u = this.bytes || (this.bytes = new Uint8Array(this.PIECE));
      g.deleteSync(w.f); g.bindBuffer(g.PIXEL_PACK_BUFFER, w.b); g.getBufferSubData(g.PIXEL_PACK_BUFFER, 0, u, 0, s.n); g.bindBuffer(g.PIXEL_PACK_BUFFER, null); (j.spare || (j.spare = [])).push(w.b); g.bindTexture(a[0], GL.textures[j.id]);
      for (var i = 0; i < s.r.length; i++) { var r = s.r[i], W = Math.max(1, p.w >> r.l), H = Math.max(1, p.h >> r.l), y = r.y * 4; g.compressedTexSubImage2D(a[1], r.l - j.skip, p.x >> r.l, (p.y >> r.l) + y, W, Math.min(H - y, r.n * 4), F, u, r.at, r.w * r.n * 16); }
    },
    // no blocks: the picture's own sizes, one by one
    copy: function (g, j, s) {
      var k = this.kit(), h = j.head, p = s.c.p, a = this.aim(g, h, p.l), l = s.l, W = Math.max(1, p.w >> l), H = Math.max(1, p.h >> l); g.bindFramebuffer(g.FRAMEBUFFER, k.f); g.framebufferTexture2D(g.FRAMEBUFFER, g.COLOR_ATTACHMENT0, g.TEXTURE_2D, s.c.t, l); g.bindTexture(a[0], GL.textures[j.id]);
      if (h.kind === 'array') g.copyTexSubImage3D(a[0], l - j.skip, p.x >> l, p.y >> l, p.l, 0, 0, W, H); else g.copyTexSubImage2D(a[1], l - j.skip, p.x >> l, p.y >> l, 0, 0, W, H); g.framebufferTexture2D(g.FRAMEBUFFER, g.COLOR_ATTACHMENT0, g.TEXTURE_2D, null, 0);
    },
    end: function (g, j, s) { g.deleteTexture(s.c.t); if (s.c.d) g.deleteTexture(s.c.d); s.c.t = s.c.d = null; },
    // differences from texel to texel, high bytes first, back to the half floats they were
    depth: function (g, j, s) {
      var p = s.p, n = p.w * p.h, u = new Uint16Array(n * p.n), d = s.d, two = p.to === 'span', id = two ? j.id2 : j.id, all = n * p.n, c, x, y, i, last; this.fits(j, two ? 1 : 0, p.w, p.h);
      for (c = 0; c < p.n; c++) for (y = 0; y < p.h; y++) { last = y ? u[(y - 1) * p.w * p.n + c] : 0; for (x = 0; x < p.w; x++) { i = c * n + y * p.w + x; last = last + (d[i] << 8 | d[all + i]) & 65535; u[(y * p.w + x) * p.n + c] = last; } }
      if (!id) { id = this.make(g, g.TEXTURE_2D_ARRAY, two ? g.RG16F : g.R16F, 1, p.w, p.h, 8); if (two) j.id2 = id; else j.id = id; }
      g.bindTexture(g.TEXTURE_2D_ARRAY, GL.textures[id]); g.texSubImage3D(g.TEXTURE_2D_ARRAY, 0, 0, 0, p.l, p.w, p.h, 1, two ? g.RG : g.RED, g.HALF_FLOAT, u); s.d = null;
    },
    close: function (j) {
      var g = GLctx, n; j.data = null; if (!j.todo) return;
      for (n = 0; n < j.todo.length; n++) { var s = j.todo[n]; if (s.b) s.b.forEach(function (b) { if (b) b.close(); }); if (s.c && s.c.t) { g.deleteTexture(s.c.t); s.c.t = null; if (s.c.d) g.deleteTexture(s.c.d); s.c.d = null; } }
      for (n = 0; n < j.wait.length; n++) { g.deleteSync(j.wait[n].f); g.deleteBuffer(j.wait[n].b); } (j.spare || []).forEach(function (b) { g.deleteBuffer(b); }); j.wait = []; j.spare = null; j.todo = [];
    },
    drop: function (id) { var t = GL.textures[id]; if (t) { GLctx.deleteTexture(t); t.name = 0; GL.textures[id] = null; } }
  },
  OchrePaintOpen__deps: ['$OchrePaint', '$GL'],
  OchrePaintOpen: function (url) { return OchrePaint.open(UTF8ToString(url)); },
  OchrePaintStep__deps: ['$OchrePaint', '$GL'],
  OchrePaintStep: function (job) {
    var t = window.ochreTurn, from = performance.now(), r; OchrePaint.hurry = !!(t && t.waiting);
    do { OchrePaint.did = false; r = OchrePaint.step(job); } while (!r && OchrePaint.did && OchrePaint.hurry && performance.now() - from < 24);
    return r;
  },
  // 0 the texture's name, 1 its width, 2 its height, 3 how many sizes, 4 the second texture of a file of depths
  OchrePaintRead__deps: ['$OchrePaint'],
  OchrePaintRead: function (job, what) { var j = OchrePaint.jobs[job - 1]; return !j ? 0 : what === 0 ? j.id : what === 1 ? j.w : what === 2 ? j.h : what === 3 ? j.sizes : j.id2; },
  OchrePaintInto__deps: ['$OchrePaint', '$GL'],
  OchrePaintInto: function (job, what, name, w, h) { OchrePaint.into(job, what, name, w, h); },
  OchrePaintDrop__deps: ['$OchrePaint', '$GL'],
  OchrePaintDrop: function (name) { OchrePaint.drop(name); },

  // A file of shapes (Runtime/Game/Menu/World/MenuStreet.cs): the browser fetches and unpacks it, it is kept out here, and the game takes a piece at a time.
  $OchreBytes__deps: ['$OchrePaint'],
  $OchreBytes: {
    jobs: [],
    open: function (url) {
      var j = { state: 0, data: null }; this.jobs.push(j);
      OchrePaint.get(url).then(function (b) {
        var u = new Uint8Array(b); return u[0] === 31 && u[1] === 139 ? new Response(new Blob([u]).stream().pipeThrough(new DecompressionStream('gzip'))).arrayBuffer() : b;      // (a host that unpacked it on the way has done it already)
      }).then(function (b) { if (j.state === 0) { j.data = new Uint8Array(b); j.state = 1; } }).catch(function (e) { j.state = -1; console.warn('Ochrebound: ' + url.split('?')[0].split('/').pop() + ' did not arrive (' + (e && e.message || e) + ')'); });
      return this.jobs.length;
    }
  },
  OchreBytesOpen__deps: ['$OchreBytes'],
  OchreBytesOpen: function (url) { return OchreBytes.open(UTF8ToString(url)); },
  // 1 here, 0 not yet, -1 it will not come
  OchreBytesState__deps: ['$OchreBytes'],
  OchreBytesState: function (job) { var j = OchreBytes.jobs[job - 1]; return j ? j.state : -1; },
  OchreBytesRead__deps: ['$OchreBytes'],
  OchreBytesRead: function (job, from, count, into) { var j = OchreBytes.jobs[job - 1]; if (!j || !j.data || from + count > j.data.length) return 0; HEAPU8.set(j.data.subarray(from, from + count), into); return count; },
  OchreBytesDrop__deps: ['$OchreBytes'],
  OchreBytesDrop: function (job) { var j = OchreBytes.jobs[job - 1]; if (j) { j.state = -1; j.data = null; } }
});
