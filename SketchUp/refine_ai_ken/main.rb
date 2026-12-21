# encoding: UTF-8
# Refine AI.ken para SketchUp · panel, menú y barra de herramientas (icono)

require 'json'
require 'base64'
require 'fileutils'

module AIken
  module Refine
    PLUGIN_DIR = File.dirname(__FILE__) unless const_defined?(:PLUGIN_DIR)
  end
end

require File.join(AIken::Refine::PLUGIN_DIR, 'core.rb')
require File.join(AIken::Refine::PLUGIN_DIR, 'net.rb')
require File.join(AIken::Refine::PLUGIN_DIR, 'capture.rb')

module AIken
  module Refine
    def self.file_url(path)
      return nil if path.nil? || path.to_s.empty? || !File.file?(path)
      p = File.expand_path(path).tr('\\', '/')
      p = '/' + p unless p.start_with?('/')
      'file://' + URI::DEFAULT_PARSER.escape(p) + "?t=#{File.mtime(path).to_i}"
    end

    def self.documents_dir
      d = File.join(home_dir, 'Documents')
      File.directory?(d) ? d : home_dir
    end

    def self.bundled_flow
      File.join(PLUGIN_DIR, 'flow', 'Refine AI.ken Contextos API.json')
    end

    # flujo para la web (ordenado, con «ANTES / DESPUÉS» y «SIN MARCA»); si no está, el de la API
    def self.bundled_web_flow
      web = File.join(PLUGIN_DIR, 'flow', 'Refine AI.ken Web.json')
      File.file?(web) ? web : bundled_flow
    end

    class Panel
      UI_KEY = 'ui_sketchup'.freeze

      def initialize
        @cfg = Refine.load_config
        @scheduler = SuScheduler.new
        @transport = AutoTransport.new(@scheduler)
        @job = nil
        @coins = nil
        @tasks = 0
        @pending_cost = nil
        cap = File.join(Refine.tmp_dir, 'su_capture.png')
        @capture_path = File.file?(cap) ? cap : nil
      end

      def visible?
        @dialog && @dialog.visible?
      end

      def show
        return @dialog.bring_to_front if visible?
        @dialog = ::UI::HtmlDialog.new(
          dialog_title: "#{APP_NAME}  v#{VERSION} #{CHANNEL}",
          preferences_key: 'AIken.RefineAI.panel',
          scrollable: false, resizable: true, width: 1220, height: 800, left: 80, top: 60,
          min_width: 900, min_height: 620, style: ::UI::HtmlDialog::STYLE_DIALOG
        )
        @dialog.set_file(File.join(PLUGIN_DIR, 'ui', 'panel.html'))
        register(@dialog)
        @dialog.show
      end

      # ---------------------------------------------------------------- JS -> Ruby
      def register(dlg)
        on(dlg, 'ready') { |_| send_init }
        on(dlg, 'saveUi') { |st| save_ui(st) }
        on(dlg, 'capture') { |st| do_capture(st) }
        on(dlg, 'browse') { |target| browse(target) }
        on(dlg, 'pasteData') { |d| paste_data(d['target'], d['dataUrl'], d['name']) }
        on(dlg, 'pasteNative') { |target| paste_native(target) }
        on(dlg, 'pasteKey') { |mode| paste_key(mode == 'force') }
        on(dlg, 'generate') { |st| generate(st) }
        on(dlg, 'cancel') { |_| @job.cancel if @job && @job.running? }
        on(dlg, 'startWeb') { |st| start_web(st) }
        on(dlg, 'webCopy') { |what| web_copy(what.to_s) }
        on(dlg, 'webOpen') { |_| ::UI.openURL(Refine.web_url(@cfg)) }
        on(dlg, 'webPick') { |_| web_pick }
        on(dlg, 'webCancel') { |_| web_cancel }
        on(dlg, 'refreshAccount') { |a| refresh_account(a.to_s == 'manual') }
        on(dlg, 'saveAccount') { |d| save_account(d) }
        on(dlg, 'saveSettings') { |d| save_settings(d) }
        on(dlg, 'openUrl') { |u| ::UI.openURL(u.to_s) if u.to_s =~ %r{\Ahttps?://} }
        on(dlg, 'openPath') { |p| open_path(p) }
        on(dlg, 'openFolder') { |p| open_path(File.dirname(p.to_s)) if p }
        on(dlg, 'exportFlow') { |_| export_flow }
        on(dlg, 'history') { |_| send_history }
        on(dlg, 'historyRemove') { |r| Refine.remove_history(r.to_s); send_history }
        on(dlg, 'useBase') { |p| post(type: 'useBase', path: p, url: Refine.file_url(p)) }
      end

      def on(dlg, name)
        dlg.add_action_callback(name) do |_ctx, arg|
          begin
            yield(arg.is_a?(String) && arg.start_with?('{', '[') ? JSON.parse(arg) : arg)
          rescue StandardError => e
            Refine.log_error(e)
            status("Error: #{e.message}")
          end
        end
      end

      # ---------------------------------------------------------------- Ruby -> JS
      def post(msg)
        return unless visible?
        @dialog.execute_script("RK.recv(#{JSON.generate(msg)})")
      end

      def status(text)
        post(type: 'status', text: text)
      end

      def account_info
        tag = (@cfg[UI_KEY] || {})['res'] || '2K'
        { type: 'account', has_key: !@cfg['api_key'].to_s.empty?, workflow_id: @cfg['workflow_id'],
          coins: Refine.tidy_credits(@coins), tasks: @tasks, billing_url: @cfg['billing_url'], updated: @acct_time,
          cost: { '1K' => Refine.avg_cost(@cfg, '1K'), '2K' => Refine.avg_cost(@cfg, '2K'), '4K' => Refine.avg_cost(@cfg, '4K') },
          time: { '1K' => Refine.avg_time(@cfg, '1K'), '2K' => Refine.avg_time(@cfg, '2K'), '4K' => Refine.avg_time(@cfg, '4K') },
          res: tag }
      end

      def send_init
        last = Refine.load_history.find { |r| File.file?(r['result'].to_s) }
        post(type: 'init', version: VERSION, channel: CHANNEL, scene: scene_label,
             contexts: CONTEXTS, views: VIEWS, moments: MOMENTS.map { |m| { from: m[0], to: m[1], icon: m[2], name: m[3], prompt: m[4] } },
             base_prompt: @cfg['base_prompt'], ui: ui_for_js,
             site_prompt: SITE_PHOTO_PROMPT, no_hour_prompt: NO_HOUR_PROMPT,
             capture: capture_info,
             settings: settings_info,
             urls: { site: @cfg['site_url'], api_key: @cfg['api_key_url'], billing: @cfg['billing_url'],
                     workspace: @cfg['workspace_url'].to_s.empty? ? @cfg['site_url'] : @cfg['workspace_url'] },
             busy: @job && @job.running?,
             last: last && history_item(last))
        post(account_info)
        refresh_account
      end

      def scene_label
        m = ::Sketchup.active_model
        return '' unless m
        name = m.title.to_s.empty? ? 'sin_titulo' : m.title.to_s
        page = m.pages && m.pages.selected_page
        page ? "#{name} · #{page.name}" : name
      rescue StandardError
        ''
      end

      def ui_for_js
        u = (@cfg[UI_KEY] || {}).dup
        u['file_url'] = Refine.file_url(u['file'])
        u['site_url'] = Refine.file_url(u['site_file'])
        u
      end

      def settings_info
        keys = %w[base_prompt output_dir app_id base_url node_image node_prompt node_scale node_save node_site
                  node_seed node_seed_refine scale_1k scale_2k scale_4k capture_long_side]
        h = Hash[keys.map { |k| [k, @cfg[k].to_s] }]
        h['capture_long_side'] = (@cfg['capture_long_side'] || 2048).to_s
        h
      end

      def capture_info
        return nil unless @capture_path && File.file?(@capture_path)
        { path: @capture_path, url: Refine.file_url(@capture_path), time: File.mtime(@capture_path).strftime('%H:%M') }
      end

      def save_ui(st)
        @cfg[UI_KEY] = st if st.is_a?(Hash)
        Refine.save_config(@cfg)
      end

      # ---------------------------------------------------------------- acciones
      def do_capture(st)
        opts = (st && st['opts']) || {}
        opts['long_side'] = (@cfg['capture_long_side'] || 2048).to_i
        path = File.join(Refine.tmp_dir, 'su_capture.png')
        Capture.capture(path, opts)
        @capture_path = path
        w, h = png_size(path)
        post(type: 'captured', capture: capture_info, size: w ? "#{w} × #{h}" : '', scene: scene_label)
        status("Captura lista#{w ? " · #{w} × #{h} px" : ''} · #{Time.now.strftime('%H:%M')}")
        @capture_path
      rescue RHError => e
        status(e.message)
        nil
      end

      def png_size(path)
        File.open(path, 'rb') do |f|
          head = f.read(24)
          return nil unless head && head[0, 8] == "\x89PNG\r\n\x1A\n".b
          head[16, 8].unpack('NN')
        end
      rescue StandardError
        nil
      end

      def browse(target)
        title = target == 'site' ? 'Foto del lugar' : 'Elegir imagen base'
        path = ::UI.openpanel(title, Refine.documents_dir, 'Imágenes|*.png;*.jpg;*.jpeg;*.webp||')
        return unless path
        post(type: 'picked', target: target, path: path, url: Refine.file_url(path))
      end

      def paste_folder
        d = File.join(Refine.tmp_dir, 'pegadas')
        FileUtils.mkdir_p(d)
        olds = Dir.glob(File.join(d, '*.png')).sort
        olds[0...-19].each { |f| File.delete(f) rescue nil } if olds.size > 19
        d
      end

      # Imagen pegada en el panel (Ctrl+V o 📋): llega como data URL
      def paste_data(target, data_url, name = nil)
        m = data_url.to_s.match(%r{\Adata:image/(png|jpeg|jpg|webp|bmp);base64,(.*)\z}m)
        return status('Lo que pegaste no es una imagen.') unless m
        ext = m[1] == 'jpeg' ? 'jpg' : m[1]
        prefix = target == 'site' ? 'lugar' : 'pegada'
        path = File.join(paste_folder, "#{prefix}_#{Time.now.strftime('%Y%m%d_%H%M%S_%L')}.#{ext}")
        File.binwrite(path, Base64.decode64(m[2]))
        post(type: 'picked', target: target, path: path, url: Refine.file_url(path), pasted: true)
      end

      # 📋 cuando el navegador no deja leer el portapapeles: lo lee Windows (PowerShell oculto)
      def paste_native(target)
        return status('Copia una imagen y pulsa Ctrl+V dentro del panel.') unless ::Sketchup.platform == :platform_win
        prefix = target == 'site' ? 'lugar' : 'pegada'
        out = File.join(paste_folder, "#{prefix}_#{Time.now.strftime('%Y%m%d_%H%M%S_%L')}")
        png = out + '.png'
        txt = out + '.txt'
        ps = <<~PS
          Add-Type -AssemblyName System.Windows.Forms, System.Drawing
          $i = [System.Windows.Forms.Clipboard]::GetImage()
          if ($i -ne $null) { $i.Save('#{png.tr('/', '\\')}', [System.Drawing.Imaging.ImageFormat]::Png); exit 0 }
          $f = [System.Windows.Forms.Clipboard]::GetFileDropList()
          if ($f.Count -gt 0) { Set-Content -LiteralPath '#{txt.tr('/', '\\')}' -Value $f[0] -Encoding UTF8; exit 0 }
          exit 3
        PS
        enc = Base64.strict_encode64(ps.encode('UTF-16LE'))
        cmd = "powershell.exe -NoProfile -STA -NonInteractive -ExecutionPolicy Bypass -EncodedCommand #{enc}"
        begin
          require 'win32ole'
          WIN32OLE.new('WScript.Shell').Run(cmd, 0, true)
        rescue LoadError, StandardError
          system(cmd)
        end
        if File.file?(png)
          post(type: 'picked', target: target, path: png, url: Refine.file_url(png), pasted: true)
        elsif File.file?(txt)
          src = File.read(txt, mode: 'r:BOM|UTF-8').strip
          File.delete(txt) rescue nil
          if File.file?(src) && src =~ /\.(png|jpe?g|webp|bmp)\z/i
            post(type: 'picked', target: target, path: src, url: Refine.file_url(src), pasted: true)
          else
            status('Lo que copiaste no es una imagen.')
          end
        else
          status('No hay ninguna imagen copiada. Copia una imagen (o un archivo de imagen) y vuelve a pegar.')
        end
      end

      # Lee texto del portapapeles de Windows (para la API key cuando el panel no puede leerlo)
      def paste_key(force)
        return post(type: 'keyText', text: '', force: force) unless ::Sketchup.platform == :platform_win
        out = File.join(Refine.tmp_dir, "clip_#{Time.now.strftime('%H%M%S%L')}.txt")
        ps = "$t = Get-Clipboard -Raw; if ($t -ne $null) { [IO.File]::WriteAllText('#{out.tr('/', '\\')}', $t.Trim()) }"
        enc = Base64.strict_encode64(ps.encode('UTF-16LE'))
        cmd = "powershell.exe -NoProfile -STA -NonInteractive -ExecutionPolicy Bypass -EncodedCommand #{enc}"
        begin
          require 'win32ole'
          WIN32OLE.new('WScript.Shell').Run(cmd, 0, true)
        rescue LoadError, StandardError
          system(cmd)
        end
        text = File.file?(out) ? File.read(out, mode: 'r:BOM|UTF-8').strip : ''
        File.delete(out) rescue nil
        post(type: 'keyText', text: text, force: force)
      end

      def open_path(path)
        return unless path && File.exist?(path.to_s)
        ::UI.openURL('file:///' + File.expand_path(path.to_s).tr('\\', '/').sub(%r{\A/+}, ''))
      end

      def export_flow
        src = Refine.bundled_flow
        dest = ::UI.savepanel('Guardar flujo para RunningHub', Refine.documents_dir, File.basename(src))
        return unless dest
        FileUtils.cp(src, dest)
        FileUtils.cp(File.join(PLUGIN_DIR, 'flow', 'sin_foto.png'), File.join(File.dirname(dest), 'sin_foto.png')) rescue nil
        post(type: 'accountMsg', html: "Flujo guardado en: #{dest}")
      end

      # ---------------------------------------------------------------- cuenta
      def client
        Client.new(@cfg['api_key'], @cfg['base_url'], @transport)
      end

      # manual: el usuario pulsó actualizar (se avisa si falla)
      def refresh_account(manual = false)
        post(account_info)
        return if @cfg['api_key'].to_s.empty? || @acct_busy
        @acct_busy = true
        post(type: 'acctBusy', on: true)
        client.account_status do |d, err|
          @acct_busy = false
          coins = err ? nil : Refine.parse_credits(d)
          @coins = coins unless coins.nil?
          unless err
            @tasks = Refine.parse_int(d['currentTaskCounts']).to_i
            @acct_time = Time.now.strftime('%H:%M')
          end
          post(type: 'acctBusy', on: false, ok: !err)
          status("No se pudieron leer los créditos: #{err.message}") if err && manual && !(@job && @job.running?)
          finish_cost_check(coins)
          post(account_info)
        end
      end

      def finish_cost_check(coins)
        return unless @pending_cost
        tag, tries, before, result = @pending_cost
        if coins && before && coins < before
          cost = Refine.tidy_credits(before - coins)
          Refine.push_measure(@cfg, 'cost_history', tag, cost)
          Refine.save_config(@cfg)
          Refine.update_history(result, 'cost' => cost, 'cost_unit' => Refine::COST_UNIT_CREDITS) if result
          post(type: 'cost', coins: cost)
          @pending_cost = nil
        elsif tries < 3
          @pending_cost = [tag, tries + 1, before, result]
          @scheduler.after(6) { refresh_account }
        else
          @pending_cost = nil
        end
      end

      def save_account(d)
        key = d['api_key'].to_s.strip
        @cfg['api_key'] = key unless key.empty? && !@cfg['api_key'].to_s.empty?
        @cfg['workflow_id'] = Refine.parse_workflow_id(d['workflow_id'])
        @cfg['base_url'] = d['base_url'].to_s.strip unless d['base_url'].to_s.strip.empty?
        @cfg = Refine.load_config.merge(@cfg)
        Refine.save_config(@cfg)
        return post(type: 'accountMsg', html: 'Pega primero tu API key.') if @cfg['api_key'].empty?
        post(type: 'accountMsg', html: 'Verificando…')
        client.account_status do |data, err|
          if err
            post(type: 'accountMsg', html: dot('#E0B050') + "Clave guardada, pero no se pudieron leer los créditos (#{h(err.message)}).")
            next post(account_info)
          end
          @coins = Refine.parse_credits(data)
          @acct_time = Time.now.strftime('%H:%M')
          text = "<b>Cuenta conectada</b>#{@coins ? " · #{Refine.tidy_credits(@coins)} #{Refine::CREDIT_UNIT}" : ''}"
          if @cfg['workflow_id'].to_s.empty?
            post(type: 'accountMsg', html: dot('#E0B050') + text + '.<br>Falta el Workflow ID de tu flujo.')
            next post(account_info)
          end
          client.workflow_node_ids(@cfg['workflow_id']) do |ids, werr|
            ids = nil if werr
            color = '#4CC38A'
            if ids && !ids.empty? && !(ids.include?(@cfg['node_image'].to_s) && ids.include?(@cfg['node_prompt'].to_s))
              color = '#E0B050'
              text += '.<br>Ese Workflow ID no parece el flujo de Refine AI.ken.'
            elsif ids && !ids.empty? && !ids.include?(@cfg['node_site'].to_s)
              color = '#E0B050'
              text += '.<br>Ese flujo es una versión anterior (sin foto del lugar). Sube el flujo nuevo.'
            elsif ids && !ids.empty?
              text += ' · flujo encontrado. Ya puedes generar.'
            else
              text += '. Ya puedes generar.'
            end
            post(type: 'accountMsg', html: dot(color) + text, ok: true)
            post(account_info)
          end
        end
      end

      def dot(color)
        "<span class=\"dot\" style=\"background:#{color}\"></span>"
      end

      def h(text)
        text.to_s.gsub('&', '&amp;').gsub('<', '&lt;').gsub('>', '&gt;')
      end

      def save_settings(d)
        d.each do |k, v|
          next unless settings_info.key?(k)
          @cfg[k] = k == 'capture_long_side' ? [[v.to_i, 512].max, 8000].min : v.to_s.strip
        end
        @cfg['base_prompt'] = DEFAULT_CONFIG['base_prompt'] if @cfg['base_prompt'].to_s.empty?
        @cfg['base_url'] = DEFAULT_CONFIG['base_url'] if @cfg['base_url'].to_s.empty?
        Refine.save_config(@cfg)
        post(type: 'settingsSaved', settings: settings_info, base_prompt: @cfg['base_prompt'])
        status('Configuración guardada.')
      end

      # ---------------------------------------------------------------- generar
      def writable?(dir)
        FileUtils.mkdir_p(dir)
        t = File.join(dir, ".refine_#{SecureRandom.hex(4)}")
        File.write(t, '')
        File.delete(t)
        true
      rescue StandardError
        false
      end

      # Junto al modelo; si esa carpeta está protegida, en Documentos
      def output_folder(mpath)
        @output_note = ''
        custom = @cfg['output_dir'].to_s
        unless custom.empty?
          return custom if writable?(custom)
          @output_note = 'No se puede escribir en tu carpeta de salida; '
        end
        unless mpath.empty?
          p = File.join(File.dirname(mpath), 'Refine_AI_Renders')
          return p if writable?(p)
          @output_note = 'La carpeta del modelo está protegida; '
        end
        d = File.join(Refine.documents_dir, 'Refine_AI_Renders')
        if writable?(d)
          @output_note += 'el render se guarda en Documentos/Refine_AI_Renders.' unless @output_note.empty?
          return d
        end
        t = File.join(Refine.tmp_dir, 'renders')
        FileUtils.mkdir_p(t)
        @output_note += "el render se guarda en #{t}."
        t
      end

      def output_path(tag)
        model = ::Sketchup.active_model
        mpath = model ? model.path.to_s : ''
        folder = output_folder(mpath)
        name = mpath.empty? ? 'sin_titulo' : File.basename(mpath, '.*')
        name = name.gsub(/[^\w\-. ]/, '_')
        stem = File.join(folder, "#{name}_#{tag}_#{Time.now.strftime('%Y%m%d_%H%M%S')}")
        # dos renders en el mismo segundo no se pisan (ni su imagen base ni su flujo)
        s = stem
        i = 2
        while File.exist?("#{s}.png") || File.exist?("#{s}_flujo.json") || !Dir.glob("#{s}_base.*").empty?
          s = "#{stem}_#{i}"
          i += 1
        end
        "#{s}.png"
      end

      def generate(st)
        if @job && @job.running?
          return status('Ya hay un render en curso.')
        end
        if @cfg['api_key'].to_s.empty?
          status('Conecta tu cuenta de RunningHub para empezar.')
          return post(type: 'needAccount', step: 3)
        end
        if @cfg['workflow_id'].to_s.empty? && @cfg['app_id'].to_s.empty?
          status('Falta el Workflow ID de tu flujo: súbelo a tu workspace de RunningHub y pega su ID (pestaña Cuenta).')
          return post(type: 'needAccount', step: 4)
        end
        save_ui(st['ui']) if st['ui']
        ui = st['ui'] || {}
        if ui['source'] == 'file'
          src = ui['file'].to_s
          return status('Elige una imagen válida.') unless File.file?(src)
        else
          src = (@capture_path && File.file?(@capture_path)) ? @capture_path : do_capture('opts' => ui['opts'] || {})
          return unless src
        end
        src = Refine.shrink_if_needed(src)
        ctx_on = ui['ctx_on'] != false
        site_real = ctx_on && ui['site_on'] && File.file?(ui['site_file'].to_s)
        return status('Elige la foto del lugar o desmarca «Usar foto real del lugar».') if ctx_on && ui['site_on'] && !site_real
        site = site_real ? Refine.shrink_if_needed(ui['site_file']) : Refine.no_site_image

        tag = %w[1K 2K 4K].include?(ui['res']) ? ui['res'] : '2K'
        cost = Refine.avg_cost(@cfg, tag)
        if @coins && cost && @coins < cost
          ans = ::UI.messagebox("Te quedan #{Refine.tidy_credits(@coins)} créditos y un render #{tag} cuesta unos #{Refine.tidy_credits(cost)}. " \
                                "Puede que no alcance.\n¿Generar de todos modos?", MB_YESNO)
          return status('Cancelado. Puedes recargar créditos en RunningHub.') unless ans == IDYES
        end
        seed = ui['seed_mode'] == 'fixed' ? [[ui['seed'].to_i, 1].max, SEED_MAX].min : rand(1..SEED_MAX)
        dest = output_path("#{tag}_v#{seed}")
        before = dest.sub(/\.png\z/, '_base' + File.extname(src).downcase)
        begin
          FileUtils.cp(src, before)
        rescue SystemCallError
          before = src
        end
        hour = ui['hour_on'] ? ui['hour'].to_i : nil
        prompt = Refine.scene_prompt(@cfg['base_prompt'], ui['context'] || 'ninguno', site_real, hour, ui['extra'].to_s, ui['view'] || 'pie', ctx_on)
        @run = { tag: tag, seed: seed, prompt: prompt, before: before, context: site_real ? 'foto' : ctx_on ? (ui['context'] || 'ninguno') : 'ninguno', hour: hour }
        @job = Job.new(@cfg.dup, image: src, prompt: prompt, scale: @cfg["scale_#{tag.downcase}"], dest: dest, seed: seed,
                                 site_path: site, site_real: site_real, scheduler: @scheduler, transport: @transport, listener: self)
        post(type: 'busy', busy: true, before: Refine.file_url(before), prompt: prompt)
        @job.start
      rescue RHError => e
        status(e.message)
      end

      # listener del trabajo
      def on_progress(text)
        status(text)
      end

      def on_phase(state, q, r)
        post(type: 'phase', state: state, queue: q, run: r, est: Refine.avg_time(@cfg, @run ? @run[:tag] : '2K'))
      end

      def on_fail(msg)
        post(type: 'busy', busy: false)
        post(type: 'phase', state: 'DONE')
        detail = ["Refine AI.ken #{VERSION} · SketchUp #{::Sketchup.version}", msg]
        if @job && @job.task_id
          detail << "Tarea: #{@job.task_id}"
          detail << "Nodos enviados: #{(@job.sent_nodes || []).join(', ')}"
        end
        detail << JSON.pretty_generate(@job.failure)[0, 6000] if @job && @job.failure
        Refine.log_event("Error: #{msg}") unless msg == 'Cancelado'
        post(type: 'failed', text: msg, detail: detail.join("\n"))
      end

      def on_done(path)
        q = @job.queue_secs.to_i
        r = @job.run_secs.to_i
        if r > 0
          Refine.push_measure(@cfg, 'time_history', @run[:tag], r)
          Refine.save_config(@cfg)
        end
        model = ::Sketchup.active_model
        scene = model && !model.path.to_s.empty? ? File.basename(model.path, '.*') : 'sin_titulo'
        rec = { 'time' => Time.now.strftime('%Y-%m-%dT%H:%M:%S'), 'result' => path, 'base' => @run[:before],
                'res' => @run[:tag], 'seed' => @run[:seed], 'prompt' => @run[:prompt], 'queue' => q, 'run' => r,
                'scene' => scene, 'context' => @run[:context], 'hour' => @run[:hour], 'app' => 'SketchUp' }
        Refine.add_history(rec)
        post(type: 'busy', busy: false)
        post(type: 'done', item: history_item(rec), note: [@job.note, @output_note].reject { |x| x.to_s.empty? }.join(' '))
        @pending_cost = [@run[:tag], 0, @job.coins_before, path] if @job.coins_before
        refresh_account
      end

      # ---------------------------------------------------------------- historial
      # ---------------------------------------------------------------- generar en la web (créditos gratis)
      # Con la API solo se gastan créditos pagados; en la web de RunningHub también sirven los gratuitos.
      def run_hidden_ps(ps)
        return false unless ::Sketchup.platform == :platform_win
        enc = Base64.strict_encode64(ps.encode('UTF-16LE'))
        cmd = "powershell.exe -NoProfile -STA -NonInteractive -ExecutionPolicy Bypass -EncodedCommand #{enc}"
        begin
          require 'win32ole'
          WIN32OLE.new('WScript.Shell').Run(cmd, 0, true)
        rescue LoadError, StandardError
          system(cmd)
        end
        true
      end

      def ps_quote(path)
        "'" + path.to_s.tr('/', '\\').gsub("'", "''") + "'"
      end

      def copy_image(path)
        @last_copy = [:image, path]
        run_hidden_ps(<<~PS)
          Add-Type -AssemblyName System.Windows.Forms, System.Drawing
          $p = #{ps_quote(path)}
          $img = [System.Drawing.Image]::FromFile($p)
          $d = New-Object System.Windows.Forms.DataObject
          $d.SetImage($img)
          $ms = New-Object System.IO.MemoryStream
          $img.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
          $d.SetData('PNG', $false, $ms)
          $fl = New-Object System.Collections.Specialized.StringCollection
          [void]$fl.Add($p)
          $d.SetFileDropList($fl)
          [System.Windows.Forms.Clipboard]::SetDataObject($d, $true)
        PS
      end

      def copy_text(text)
        @last_copy = [:text, text]
        tmp = File.join(Refine.tmp_dir, "prompt_#{Time.now.strftime('%H%M%S%L')}.txt")
        File.write(tmp, text.to_s, mode: 'w:UTF-8')
        run_hidden_ps("Set-Clipboard -Value ([IO.File]::ReadAllText(#{ps_quote(tmp)}, [Text.Encoding]::UTF8))")
        File.delete(tmp) rescue nil
      end

      def start_web(st)
        return status('Espera a que termine el render en curso.') if @job && @job.running?
        if @cfg['workflow_id'].to_s.strip.empty?
          status('Falta el Workflow ID de tu flujo: súbelo a tu workspace de RunningHub y pega su ID (pestaña Cuenta).')
          return post(type: 'needAccount', step: 4)
        end
        save_ui(st['ui']) if st['ui']
        ui = st['ui'] || {}
        if ui['source'] == 'file'
          src = ui['file'].to_s
          return status('Elige una imagen válida.') unless File.file?(src)
        else
          src = (@capture_path && File.file?(@capture_path)) ? @capture_path : do_capture('opts' => ui['opts'] || {})
          return unless src
        end
        ctx_on = ui['ctx_on'] != false
        site_real = ctx_on && ui['site_on'] && File.file?(ui['site_file'].to_s)
        return status('Elige la foto del lugar o desmarca «Usar foto real del lugar».') if ctx_on && ui['site_on'] && !site_real
        tag = %w[1K 2K 4K].include?(ui['res']) ? ui['res'] : '2K'
        dest = output_path("#{tag}_web")
        before = dest.sub(/\.png\z/, '_base' + File.extname(src).downcase)
        begin
          FileUtils.cp(src, before)
        rescue SystemCallError
          before = src
        end
        hour = ui['hour_on'] ? ui['hour'].to_i : nil
        prompt = Refine.scene_prompt(@cfg['base_prompt'], ui['context'] || 'ninguno', site_real, hour, ui['extra'].to_s, ui['view'] || 'pie', ctx_on)
        seed = ui['seed_mode'] == 'fixed' ? [[ui['seed'].to_i, 1].max, SEED_MAX].min : rand(1..SEED_MAX)
        @web = { src: src, site: site_real ? ui['site_file'].to_s : nil, site_real: site_real, tag: tag, dest: dest, before: before,
                 prompt: prompt, seed: seed, scale: @cfg["scale_#{tag.downcase}"].to_s, flow: dest.sub(/\.png\z/, '_flujo.json'),
                 context: site_real ? 'foto' : ctx_on ? (ui['context'] || 'ninguno') : 'ninguno', hour: hour, started: Time.now,
                 watcher: Refine::DownloadWatcher.new(Refine.downloads_dir, Time.now), ignore_until: Time.now }
        post(type: 'webStart', before: Refine.file_url(before), tag: tag, scale: @web[:scale], site: site_real, ready: false)
        status('Preparando tu flujo para RunningHub…')
        prepare_web(@web)
      rescue RHError => e
        status(e.message)
      end

      # sube las imágenes (no gasta créditos) y escribe el flujo configurado
      def prepare_web(w)
        if @cfg['api_key'].to_s.empty?
          return finish_prepare(w, nil, nil, 'sin cuenta conectada')
        end
        c = client
        c.upload_image(Refine.shrink_if_needed(w[:src])) do |image, err|
          next finish_prepare(w, nil, nil, err.message) if err
          site = w[:site_real] ? Refine.shrink_if_needed(w[:site]) : Refine.no_site_image
          c.upload_image(site) do |site_name, err2|
            err2 ? finish_prepare(w, nil, nil, err2.message) : finish_prepare(w, image, site_name, nil)
          end
        end
      rescue RHError => e
        finish_prepare(w, nil, nil, e.message)
      end

      def finish_prepare(w, image, site_name, note)
        return unless @web.equal?(w)
        begin
          flow = Refine.build_web_flow(Refine.bundled_web_flow, @cfg, w[:prompt], w[:scale], w[:seed], image, site_name)
          File.write(w[:flow], JSON.generate(flow), mode: 'w:UTF-8')
        rescue StandardError => e
          @web = nil
          post(type: 'webEnd')
          return status("No se pudo preparar el flujo: #{e.message}")
        end
        w[:uploaded] = !image.nil? && !site_name.nil?
        Refine.log_event("Web: flujo listo #{w[:flow]}" + (w[:uploaded] ? " · imágenes #{image}, #{site_name}" : " · sin subir imágenes (#{note})"))
        copy_image(w[:src]) unless w[:uploaded]
        start_clip_watch(w)
        post(type: 'webReady', uploaded: w[:uploaded], flow: w[:flow], dir: w[:watcher].dir, site: w[:site_real])
        status(w[:uploaded] ? 'Flujo listo · arrástralo a RunningHub y pulsa Run.' : "Flujo listo · la imagen va con Ctrl+V (no se pudo subir: #{note}).")
        show_in_folder(w[:flow])
        ::UI.openURL(Refine.web_url(@cfg))
        schedule_web_poll
      end

      def show_in_folder(path)
        return unless ::Sketchup.platform == :platform_win
        Process.detach(Process.spawn('explorer.exe', "/select,\"#{path.tr('/', '\\')}\""))
      rescue StandardError
        open_path(File.dirname(path))
      end

      # «Copiar imagen» en la vista previa: un PowerShell oculto guarda lo copiado en una carpeta que se vigila
      def start_clip_watch(w)
        dir = File.join(Refine.tmp_dir, "web_clip_#{Time.now.strftime('%H%M%S%L')}")
        FileUtils.mkdir_p(dir)
        w[:clip_dir] = dir
        w[:clip_stop] = File.join(dir, 'stop')
        w[:clip] = Refine::DownloadWatcher.new(dir, Time.now)
        return unless ::Sketchup.platform == :platform_win
        enc = Base64.strict_encode64(Refine.clipboard_watch_script(dir, w[:clip_stop]).encode('UTF-16LE'))
        cmd = "powershell.exe -NoProfile -STA -NonInteractive -ExecutionPolicy Bypass -EncodedCommand #{enc}"
        begin
          require 'win32ole'
          WIN32OLE.new('WScript.Shell').Run(cmd, 0, false)
        rescue LoadError, StandardError
          nil
        end
      end

      def stop_clip_watch(w)
        File.write(w[:clip_stop], '') if w && w[:clip_stop] && File.directory?(File.dirname(w[:clip_stop]))
      rescue StandardError
        nil
      end

      def schedule_web_poll
        @scheduler.after(1.2) do
          next unless @web
          poll_web
          schedule_web_poll if @web
        end
      end

      def poll_web
        w = @web
        return unless w
        f = w[:watcher].poll
        return import_web(f) if f
        return unless w[:clip]
        c = w[:clip].poll
        # lo que copia el propio panel (botones «Copiar imagen») no cuenta como resultado
        import_web(c) if c && File.mtime(c) > w[:ignore_until]
      end

      def web_copy(what)
        return unless @web
        @web[:ignore_until] = Time.now + 3
        case what
        when 'image' then copy_image(@web[:src]); status('Imagen copiada: pégala en el nodo «IMAGEN».')
        when 'site' then @web[:site] && copy_image(@web[:site]); status('Foto del lugar copiada: pégala en «FOTO DEL LUGAR».')
        when 'show' then show_in_folder(@web[:flow])
        end
      end

      def web_pick
        return unless @web
        f = ::UI.openpanel('Elegir el render descargado de RunningHub', @web[:watcher].dir, 'Imágenes|*.png;*.jpg;*.jpeg;*.webp||')
        import_web(f) if f && File.file?(f)
      end

      def web_cancel
        return unless @web
        stop_clip_watch(@web)
        @web = nil
        post(type: 'webEnd')
        status('Generación en la web cancelada.')
      end

      def import_web(file)
        w = @web
        return unless w
        ext = File.extname(file).downcase
        dest = w[:dest].sub(/\.png\z/, ext.empty? ? '.png' : ext)
        FileUtils.cp(file, dest)
        stop_clip_watch(w)
        @web = nil
        model = ::Sketchup.active_model
        scene = model && !model.path.to_s.empty? ? File.basename(model.path, '.*') : 'sin_titulo'
        rec = { 'time' => Time.now.strftime('%Y-%m-%dT%H:%M:%S'), 'result' => dest, 'base' => w[:before], 'res' => w[:tag], 'seed' => w[:seed],
                'prompt' => w[:prompt], 'scene' => scene, 'context' => w[:context], 'hour' => w[:hour], 'app' => 'SketchUp', 'via' => 'web' }
        Refine.add_history(rec)
        Refine.log_event("Web: render traído de #{file}")
        post(type: 'webEnd')
        post(type: 'done', item: history_item(rec), note: 'generado en la web de RunningHub')
        refresh_account
      end

      def history_item(r)
        { result: r['result'], base: r['base'], url: Refine.file_url(r['result']), base_url: Refine.file_url(r['base']),
          res: r['res'], seed: r['seed'], time: r['time'].to_s[0, 16].tr('T', ' '), scene: r['scene'], prompt: r['prompt'],
          context: r['context'], hour: r['hour'], cost: r['cost'], cost_unit: r['cost_unit'], via: r['via'], run: r['run'], queue: r['queue'], app: r['app'] || '3ds Max' }
      end

      def send_history
        items = Refine.load_history.select { |r| File.file?(r['result'].to_s) }.first(80).map { |r| history_item(r) }
        post(type: 'history', items: items)
      end
    end

    def self.panel
      @panel ||= Panel.new
    end

    unless file_loaded?(__FILE__)
      cmd = ::UI::Command.new(APP_NAME) { Refine.panel.show }
      cmd.tooltip = 'Render con IA (RunningHub)'
      cmd.status_bar_text = 'Refine AI.ken: convierte la vista en un render con IA'
      icons = File.join(PLUGIN_DIR, 'icons')
      if ::Sketchup.platform == :platform_win && ::Sketchup.version.to_i >= 16
        cmd.small_icon = File.join(icons, 'refine.svg')
        cmd.large_icon = File.join(icons, 'refine.svg')
      else
        cmd.small_icon = File.join(icons, 'refine_16.png')
        cmd.large_icon = File.join(icons, 'refine_24.png')
      end
      ::UI.menu('Extensions').add_item(cmd)
      tb = ::UI::Toolbar.new(APP_NAME)
      tb.add_item(cmd)
      tb.get_last_state == TB_NEVER_SHOWN ? tb.show : tb.restore
      file_loaded(__FILE__)
    end
  end
end
