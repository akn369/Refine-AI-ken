# encoding: UTF-8
# Refine AI.ken · núcleo compartido (sin dependencias de SketchUp)
#
# Configuración, prompt (contexto + hora + foto del lugar), historial y el
# trabajo contra la API de RunningHub. Usa la misma carpeta que el plugin de
# 3ds Max (~/.refine_ai_ken): la cuenta, el Workflow ID y el historial se
# comparten entre programas.

require 'json'
require 'securerandom'
require 'fileutils'
require 'uri'

module AIken
  module Refine
    VERSION = '0.9.19'.freeze
    # AI App pública de Refine AI.ken en RunningHub: el modo API la usa por defecto (cuenta para las recompensas de creador)
    DEFAULT_APP_ID = '2114488147722715138'.freeze
    # workflow público de Refine AI.ken: lo abre «Generar en la web» si el usuario no tiene su propio Workflow ID
    DEFAULT_WEB_WORKFLOW_ID = '2134806694889885698'.freeze
    CHANNEL = 'BETA'.freeze
    APP_NAME = 'Refine AI.ken'.freeze
    HOST = 'SketchUp'.freeze unless const_defined?(:HOST)

    def self.home_dir
      if ENV['USERPROFILE'] && !ENV['USERPROFILE'].empty?
        ENV['USERPROFILE'].tr('\\', '/')
      else
        Dir.home
      end
    end

    def self.config_dir
      @config_dir || File.join(home_dir, '.refine_ai_ken')
    end

    def self.config_dir=(dir)
      @config_dir = dir
    end

    def self.config_path
      File.join(config_dir, 'config.json')
    end

    def self.history_path
      File.join(config_dir, 'history.json')
    end

    def self.tmp_dir
      d = File.join(config_dir, 'tmp')
      FileUtils.mkdir_p(d)
      d
    end

    HISTORY_MAX = 300
    SEED_MAX = 999_999
    MAX_UPLOAD_BYTES = 9 * 1024 * 1024

    DEFAULT_CONFIG = {
      'api_key' => '',
      'app_id' => DEFAULT_APP_ID,
      'web_workflow_id' => DEFAULT_WEB_WORKFLOW_ID,
      'workflow_id' => '',
      'flow_version' => 3,
      'base_url' => 'https://www.runninghub.ai',
      'base_prompt' => 'High Definition HD, Increase Detail, 4k',
      'node_image' => '262',
      'node_prompt' => '236',
      'node_scale' => '238',
      'node_save' => '260',
      'node_site' => '296',
      'node_seed' => '263',
      'node_seed_refine' => '248',
      'scale_1k' => '1',
      'scale_2k' => '2',
      'scale_4k' => '4',
      'res_scheme' => 2,
      'output_dir' => '',
      'poll_seconds' => 5,
      'timeout_minutes' => 30,
      'site_url' => 'https://www.runninghub.ai',
      'api_key_url' => 'https://www.runninghub.ai/call-api/bill-task?tab=keys&type=consumer',
      'billing_url' => 'https://www.runninghub.ai/call-api/bill-task',
      'cost_history' => { '1K' => [], '2K' => [], '4K' => [] },
      'time_history' => { '1K' => [135], '2K' => [], '4K' => [] }
    }.freeze

    ERRORS_ES = {
      810 => 'El flujo no está guardado o todavía no se corrió desde la web. Ábrelo en RunningHub, ' \
             'guárdalo y córrelo una vez con cualquier imagen; luego vuelve a generar.',
      380 => 'No se encontró el flujo. Revisa el Workflow ID en Cuenta.',
      821 => 'No te alcanzan los créditos pagados de RunningHub: con la API solo se gastan créditos comprados (los gratuitos no sirven). Recarga en RunningHub > tu perfil > Credits package > Top up, o usa «Generar en la web · créditos gratis».',
      416 => 'No te alcanzan los créditos de RunningHub. Recarga en RunningHub > tu perfil > Credits package > Top up y vuelve a generar.',
      412 => 'La API key no es válida. Vuelve a conectarla en Cuenta.',
      421 => 'Tu cola de RunningHub está llena (hay otra tarea en curso).',
      814 => 'Llegaste al límite de tareas en cola de tu plan de RunningHub.',
      901 => 'La AI App de Refine AI.ken no está disponible ahora en RunningHub (puede estar en revisión). Vuelve a intentarlo más tarde, usa «Generar en la web · créditos gratis», o usa tu propio flujo: deja vacío el AI App ID en Cuenta > Ajustes avanzados.'
    }.freeze
    QUEUE_FULL_CODES = [421, 814].freeze
    STILL_WORKING_CODES = { 804 => 'RUNNING', 813 => 'QUEUED' }.freeze
    STATUS_ES = {
      'QUEUED' => 'En cola en RunningHub (esperando una máquina libre)…',
      'RUNNING' => 'Generando en RunningHub…',
      'SUCCESS' => 'Terminado',
      'FAILED' => 'Falló en RunningHub'
    }.freeze

    # ------------------------------------------------------------ entorno
    # clave, etiqueta, entorno visto desde el suelo (a pie / elevada), entorno visto desde arriba (dron)
    CONTEXTS = [
      ['ninguno', 'Ninguno', 'same surroundings as reference', 'same surroundings as reference'],
      ['selva', '🌴 Selva', 'Amazon rainforest surroundings, tall broadleaf trees and palms behind the building, dense green canopy, tropical plants and green lawn around it', 'Amazon rainforest surroundings seen from above, dense green tree canopy around the site, green lawn and tropical plants next to the building'],
      ['andino', '⛰ Andino', 'semi-arid Andean landscape, dry golden grass, scattered eucalyptus trees, brown mountains in the distance', 'semi-arid Andean terrain seen from above, dry golden grass and scattered eucalyptus trees around the site, brown mountains at the horizon'],
      ['desierto', '🏜 Desierto', 'coastal desert surroundings, golden sand dunes in the distance, sandy ground with a few dry shrubs and rocks around the building', 'coastal desert terrain seen from above, sandy ground with wind ripples and a few dry shrubs around the site, dunes at the horizon'],
      ['playa', '🏖 Playa', 'coastal beach surroundings, light sand, ocean in the distance, scattered palm trees, low coastal vegetation', 'beachfront site seen from above, light sand, ocean along one side, scattered palm trees and low coastal vegetation'],
      ['hielo', '❄ Hielo', 'high Andean setting, snow-capped mountains in the distance, snow on the ground and roofs, clean facade, warm interior lights on', 'high Andean terrain seen from above, snow on the ground and roofs around the site, snow-capped mountains at the horizon, warm interior lights on'],
      ['urbano', '🏘 Urbano', 'upscale residential neighborhood, modern neighbor houses on both sides, trees and gardens, paved street with sidewalk in front', 'upscale residential neighborhood seen from above, modern neighbor houses with flat and hipped roofs around the site, trees, gardens and paved streets, wooded hills in the distance']
    ].freeze
    CONTEXT_PROMPT = Hash[CONTEXTS.map { |k, _, p, _| [k, p] }].freeze
    CONTEXT_PROMPT_AERIAL = Hash[CONTEXTS.map { |k, _, _, a| [k, a] }].freeze
    # tipo de vista: ancla la altura y el ángulo de la cámara para que el entorno no reemplace la escena
    VIEWS = [
      ['pie', 'A pie', 'eye-level view, same camera height and angle as reference, building unchanged'],
      ['elevada', 'Elevada', 'elevated view, same camera height and angle as reference, building unchanged'],
      ['dron', 'Dron', 'aerial drone view, same camera height and angle as reference, building and site layout unchanged']
    ].freeze
    VIEW_PROMPT = Hash[VIEWS.map { |k, _, p| [k, p] }].freeze
    SITE_PHOTO_PROMPT = 'place the building from image 1 into the setting of image 2, same terrain, vegetation and ' \
                        'surroundings as image 2, building unchanged'.freeze

    MOMENTS = [
      [5, 7, '🌅', 'Amanecer', 'early sunrise, soft warm low sunlight, pale pink and light blue sky, gentle long shadows'],
      [8, 10, '🌤', 'Mañana', 'morning daylight, fresh bright sunlight, clear blue sky, crisp soft shadows'],
      [11, 13, '☀', 'Mediodía', 'midday, high overhead sun, bright neutral daylight, short sharp shadows, deep blue sky'],
      [14, 16, '🌤', 'Tarde', 'afternoon daylight, warm bright sunlight, blue sky with a few white clouds, medium soft shadows'],
      [17, 18, '🌇', 'Atardecer', 'golden hour sunset, warm low sunlight, long soft shadows, orange and pink sky, ' \
                                 'warm interior lights starting to glow'],
      [19, 19, '🌆', 'Hora azul', 'blue hour after sunset, deep blue twilight sky, warm interior lights on, ' \
                                 'soft facade lighting, street lamps on'],
      [20, 4, '🌙', 'Noche', 'night scene, dark night sky, warm interior lights on, soft facade and landscape lighting, ' \
                           'street lamps glowing']
    ].freeze
    NO_HOUR_PROMPT = 'same lighting and sky as reference'.freeze

    def self.moment_for_hour(hour)
      h = hour.to_i % 24
      return 6 if h < 5 || h >= 20
      [h >= 8, h >= 11, h >= 14, h >= 17, h >= 19].count(true)
    end

    def self.build_prompt(base, *extras)
      items = [base] + extras.flatten
      parts = items.compact.map { |p| p.to_s.strip.sub(/\A,+/, '').sub(/,+\z/, '').strip }
      parts.reject(&:empty?).join(', ')
    end

    # Prompt final = base + vista (cámara) + entorno (contexto o foto del lugar) + hora del día + indicaciones extra
    # Con el entorno apagado no se agrega vista ni entorno; con todo apagado queda solo el prompt base.
    def self.scene_prompt(base, context = 'ninguno', site_photo = false, hour = nil, extra = '', view = 'pie', context_on = true)
      table = view == 'dron' ? CONTEXT_PROMPT_AERIAL : CONTEXT_PROMPT
      surround = !context_on ? nil : (site_photo ? SITE_PHOTO_PROMPT : (table[context] || table['ninguno']))
      light = hour.nil? ? (context_on ? NO_HOUR_PROMPT : nil) : MOMENTS[moment_for_hour(hour)][4]
      build_prompt(base, context_on ? (VIEW_PROMPT[view] || VIEW_PROMPT['pie']) : nil, surround, light, extra)
    end

    def self.parse_workflow_id(text)
      t = text.to_s.strip
      m = t.match(%r{workflow/(\d{8,})}) || t.match(/(\d{12,})/)
      m ? m[1] : t
    end

    def self.parse_int(value)
      Integer(Float(value.to_s.strip))
    rescue ArgumentError, TypeError
      nil
    end

    def self.fmt_secs(secs)
      s = [secs.to_i, 0].max
      format('%d:%02d', s / 60, s % 60)
    end

    # ------------------------------------------------------------ configuración
    def self.read_json(path)
      return nil unless File.file?(path)
      JSON.parse(File.read(path, mode: 'r:UTF-8'))
    rescue JSON::ParserError, SystemCallError
      nil
    end

    def self.load_config
      saved = read_json(config_path)
      cfg = Marshal.load(Marshal.dump(DEFAULT_CONFIG))
      cfg.merge!(saved) if saved.is_a?(Hash)
      # misma migración que el plugin de 3ds Max: el flujo nuevo corre en el workspace de cada uno
      if saved.is_a?(Hash) && saved['flow_version'] != DEFAULT_CONFIG['flow_version']
        if !saved['app_id'].to_s.empty? || !saved['workflow_id'].to_s.empty?
          cfg['old_ids'] = { 'app_id' => saved['app_id'].to_s, 'workflow_id' => saved['workflow_id'].to_s }
        end
        cfg['app_id'] = ''
        cfg['workflow_id'] = ''
        cfg['node_site'] = DEFAULT_CONFIG['node_site']
        cfg['flow_version'] = DEFAULT_CONFIG['flow_version']
      end
      cfg['workflow_id'] = parse_workflow_id(cfg['workflow_id'])
      # una sola vez al actualizar: se pone la AI App de Refine AI.ken aunque hubiera otro ID guardado de versiones
      # anteriores; si luego el usuario la cambia o la borra en Ajustes avanzados, se respeta
      if cfg['app_default'].to_s != DEFAULT_APP_ID
        cfg['app_id'] = DEFAULT_APP_ID
        cfg['app_default'] = DEFAULT_APP_ID
      end
      # un Workflow ID pegado en el campo de la AI App no es una app
      wf = cfg['workflow_id'].to_s.strip
      cfg['app_id'] = DEFAULT_APP_ID if !wf.empty? && cfg['app_id'].to_s.strip == wf
      cfg['cost_history'] = Marshal.load(Marshal.dump(DEFAULT_CONFIG['cost_history'])) unless cfg['cost_history'].is_a?(Hash)
      cfg['time_history'] = Marshal.load(Marshal.dump(DEFAULT_CONFIG['time_history'])) unless cfg['time_history'].is_a?(Hash)
      # RunningHub cambió los RH coins por créditos: los costos medidos en coins ya no sirven para estimar
      if cfg['cost_unit'] != COST_UNIT_CREDITS
        cfg['cost_history'] = Marshal.load(Marshal.dump(DEFAULT_CONFIG['cost_history']))
        cfg['cost_unit'] = COST_UNIT_CREDITS
      end
      cfg
    end

    # Guarda sin borrar lo que otros programas (3ds Max, Revit) tengan en el archivo
    def self.save_config(cfg)
      FileUtils.mkdir_p(config_dir)
      current = read_json(config_path)
      merged = current.is_a?(Hash) ? current.merge(cfg) : cfg
      tmp = config_path + '.tmp'
      File.write(tmp, JSON.pretty_generate(merged), mode: 'w:UTF-8')
      File.rename(tmp, config_path)
      merged
    end

    def self.avg_of(list)
      vals = (list || []).select { |v| v.is_a?(Numeric) && v > 0 }
      vals.empty? ? nil : vals.inject(:+) / vals.size.to_f
    end

    def self.avg_cost(cfg, tag)
      avg_of((cfg['cost_history'] || {})[tag])
    end

    def self.avg_time(cfg, tag)
      avg_of((cfg['time_history'] || {})[tag])
    end

    # Saldo de la cuenta. RunningHub pasó de "RH coins" a "créditos": se aceptan los nombres nuevos
    # si la API los manda (remainPoint = «Credits package» de la web) y, si no, remainCoins.
    COST_UNIT_CREDITS = 'credits'.freeze
    CREDIT_KEYS = %w[remainPoint remainPoints remainCredits remainCredit remain_credits credits creditBalance credit remainPoints points remainCoins remain_coins].freeze
    CREDIT_UNIT = 'créditos'.freeze

    def self.parse_credits(d)
      return nil unless d.is_a?(Hash)
      CREDIT_KEYS.each do |k|
        v = d[k]
        next if v.nil? || v.is_a?(Hash) || v.is_a?(Array)
        f = (Float(v.to_s.strip) rescue nil)
        return f unless f.nil?
      end
      nil
    end

    # 880.0 -> 880 · 12.5 -> 12.5
    def self.tidy_credits(v)
      return nil if v.nil?
      r = v.to_f.round(2)
      (r - r.round).abs < 0.005 ? r.round : r
    end

    # ------------------------------------------------------------ generar en la web (créditos gratuitos)
    # Con la API solo se gastan créditos pagados; en la web también sirven los gratuitos.
    WEB_IMAGE_EXTS = %w[.png .jpg .jpeg .webp].freeze
    class << self
      attr_accessor :downloads_override   # pruebas
    end

    def self.web_url(cfg)
      # tu propio workflow si lo tienes; si no, el workflow público de Refine AI.ken
      id = cfg['workflow_id'].to_s.strip
      id = cfg['web_workflow_id'].to_s.strip if id.empty?
      site = cfg['site_url'].to_s.strip.sub(%r{/+\z}, '')
      site = 'https://www.runninghub.ai' if site.empty?
      id.empty? ? site : "#{site}/workflow/#{id}"
    end

    # carpeta de Descargas del usuario (puede estar movida a otro disco)
    def self.downloads_dir
      return downloads_override if downloads_override
      begin
        require 'win32/registry'
        key = 'Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders'
        dir = Win32::Registry::HKEY_CURRENT_USER.open(key) { |r| r['{374DE290-123F-4565-9164-39C4925E467B}'] }
        dir = dir.to_s.gsub(/%([^%]+)%/) { ENV[Regexp.last_match(1)] || Regexp.last_match(0) }
        return dir if !dir.empty? && File.directory?(dir)
      rescue LoadError, StandardError
        nil
      end
      File.join(ENV['USERPROFILE'] || Dir.home, 'Downloads')
    end

    # Vigila Descargas: devuelve la primera imagen nueva cuando terminó de bajarse (tamaño estable)
    class DownloadWatcher
      attr_reader :dir

      def initialize(dir, since = Time.now)
        @dir = dir
        @since = since
        @before = {}
        @sizes = {}
        list.each { |f| @before[f] = (File.mtime(f) rescue nil) }
      end

      def list
        return [] unless File.directory?(@dir)
        Dir.children(@dir).map { |n| File.join(@dir, n) }
           .select { |f| WEB_IMAGE_EXTS.include?(File.extname(f).downcase) && File.file?(f) }
      rescue StandardError
        []
      end

      def poll
        list.each do |f|
          begin
            m = File.mtime(f)
            old = @before[f]
            next if old && m <= old
            if !@before.key?(f) && m < @since - 5
              @before[f] = m
              next
            end
            len = File.size(f)
            if len.positive? && @sizes[f] == len
              @before[f] = m
              @sizes.delete(f)
              return f
            end
            @sizes[f] = len
          rescue StandardError
            next
          end
        end
        nil
      end
    end

    # Flujo listo para la web: el flujo de Refine AI.ken (formato del editor) con lo elegido en el panel
    # y un nodo «Vista previa» con la imagen final, que no lleva marca de agua.
    WEB_PREVIEW_TITLE = 'SIN MARCA · clic derecho > Guardar imagen'.freeze

    def self.build_web_flow(template, cfg, prompt, scale, seed, image, site)
      flow = JSON.parse(File.read(template, mode: 'r:BOM|UTF-8'))
      nodes = flow['nodes']
      raise RHError, 'El flujo de Refine AI.ken está dañado: reinstala la extensión.' unless nodes.is_a?(Array)
      find = ->(id) { nodes.find { |n| n['id'].to_s == id.to_s } }
      set0 = lambda do |id, v|
        n = find.call(id)
        n['widgets_values'][0] = v if n && n['widgets_values'].is_a?(Array) && !n['widgets_values'].empty?
      end
      set0.call(cfg['node_prompt'], prompt)
      sc = Float(scale.to_s) rescue nil
      set0.call(cfg['node_scale'], (sc - sc.round).abs < 1e-9 ? sc.round : sc) if sc
      [cfg['node_seed'], cfg['node_seed_refine']].each do |id|
        n = find.call(id)
        next unless n && n['widgets_values'].is_a?(Array)
        w = n['widgets_values']
        i = n['type'] == 'KSamplerAdvanced' ? 1 : 0
        next if w.size <= i
        w[i] = seed.to_i
        w[i + 1] = 'fixed' if w[i + 1].is_a?(String) && %w[fixed randomize increment decrement].include?(w[i + 1])
      end
      set0.call(cfg['node_image'], image) if image
      set0.call(cfg['node_site'], site) if site
      add_web_preview(flow, nodes, find.call(cfg['node_save']))
      nodes.each { |n| sync_named(n) }
      flow
    end

    # el editor de RunningHub guarda también los valores por nombre: se copian de widgets_values
    def self.sync_named(n)
      named = n['widgets_values_named']
      w = n['widgets_values']
      return unless named.is_a?(Hash) && w.is_a?(Array) && named.size == w.size
      named.keys.each_with_index { |k, i| named[k] = w[i] }
    end

    # El «Runninghub Captioner» (descripción automática con IA de RunningHub) falla seguido en la web:
    # se apaga y el texto que recibía (p. ej. el del Deepcleaner) pasa a ser el prompt del panel.
    def self.skip_captioner(flow, nodes, prompt)
      links = flow['links']
      return unless links.is_a?(Array)
      nodes.select { |n| n['type'].to_s.downcase.include?('captioner') }.each do |cap|
        cap['mode'] = 2
        (cap['outputs'] || []).each do |o|
          (o['links'] || []).dup.each do |lid|
            l = links.find { |x| x.is_a?(Array) && x[0] == lid }
            next unless l
            links.delete(l)
            target = nodes.find { |n| n['id'] == l[3] }
            next unless target
            ins = target['inputs'] || []
            inp = ins.find { |i| i['link'] == lid }
            tw = target['widgets_values']
            if inp && inp['widget'] && tw.is_a?(Array) && !tw.empty?
              ins.index(inp) == ins.size - 1 ? ins.delete(inp) : inp['link'] = nil
              tw[0] = prompt
            elsif inp
              inp['link'] = nil
              target['mode'] = 2
            end
          end
          o['links'] = [] if o['links'].is_a?(Array)
        end
      end
    end

    def self.add_web_preview(flow, nodes, save)
      links = flow['links']
      return unless save && links.is_a?(Array)
      return if nodes.any? { |n| n['title'].to_s.include?('SIN MARCA') }   # el flujo para la web ya la trae
      inp = (save['inputs'] || []).find { |i| i['type'] == 'IMAGE' || i['name'] == 'images' }
      return unless inp && inp['link']
      src = links.find { |l| l.is_a?(Array) && l[0].to_i == inp['link'].to_i }
      return unless src
      node_id = [flow['last_node_id'].to_i, nodes.map { |n| n['id'].to_i }.max.to_i].max + 1
      link_id = [flow['last_link_id'].to_i, links.map { |l| l[0].to_i }.max.to_i].max + 1
      x, y = save['pos'].is_a?(Array) ? save['pos'] : [0, 0]
      w, h = save['size'].is_a?(Array) ? save['size'] : [420, 520]
      w = [w.to_f, 300].max
      h = [h.to_f, 300].max
      nodes << { 'id' => node_id, 'type' => 'PreviewImage', 'pos' => [x.to_f + w + 40, y.to_f], 'size' => [w, h], 'flags' => {},
                 'order' => save['order'].to_i + 1, 'mode' => 0,
                 # igual que los nodos de vista previa del editor de RunningHub (salidas image_urls e images)
                 'inputs' => [{ 'label' => 'images', 'name' => 'images', 'type' => 'IMAGE', 'link' => link_id }],
                 'outputs' => [{ 'label' => 'image_urls', 'name' => 'image_urls', 'type' => 'STRING', 'links' => nil },
                               { 'label' => 'images', 'name' => 'images', 'type' => 'IMAGE', 'links' => nil }],
                 'title' => WEB_PREVIEW_TITLE, 'properties' => { 'Node name for S&R' => 'PreviewImage', 'widget_ue_connectable' => {} },
                 'widgets_values' => [], 'widgets_values_named' => {},
                 'color' => '#C2410C', 'bgcolor' => '#3B2218' }
      links << [link_id, src[1], src[2], node_id, 0, 'IMAGE']
      origin = nodes.find { |n| n['id'].to_s == src[1].to_s }
      out = origin && origin['outputs'].is_a?(Array) ? origin['outputs'][src[2].to_i] : nil
      if out.is_a?(Hash)
        out['links'] = [] unless out['links'].is_a?(Array)
        out['links'] << link_id
      end
      flow['last_node_id'] = node_id
      flow['last_link_id'] = link_id
    end

    # PowerShell en segundo plano: guarda en 'dir' cada imagen nueva que se copie al portapapeles
    # (para «Copiar imagen» en la vista previa de RunningHub). Termina al aparecer 'stop' o a los 45 minutos.
    def self.clipboard_watch_script(dir, stop)
      q = ->(p) { "'" + p.to_s.tr('/', '\\').gsub("'", "''") + "'" }
      <<~PS
        Add-Type -AssemblyName System.Windows.Forms, System.Drawing
        Add-Type -Name C -Namespace RefineAIken -MemberDefinition '[DllImport("user32.dll")] public static extern uint GetClipboardSequenceNumber();'
        $dir = #{q.call(dir)}; $stop = #{q.call(stop)}
        $seq = [RefineAIken.C]::GetClipboardSequenceNumber(); $end = (Get-Date).AddMinutes(45)
        while ((Get-Date) -lt $end -and -not (Test-Path -LiteralPath $stop)) {
          Start-Sleep -Milliseconds 700
          $s = [RefineAIken.C]::GetClipboardSequenceNumber()
          if ($s -ne $seq) {
            $seq = $s
            try {
              if ([System.Windows.Forms.Clipboard]::ContainsImage()) {
                $i = [System.Windows.Forms.Clipboard]::GetImage()
                $p = Join-Path $dir ('copiada_' + $s + '.png')
                $i.Save($p + '.part', [System.Drawing.Imaging.ImageFormat]::Png)
                Move-Item -LiteralPath ($p + '.part') -Destination $p -Force
              }
            } catch {}
          }
        }
      PS
    end

    def self.log_account(d)
      return unless d.is_a?(Hash)
      keys = d.keys.map(&:to_s).sort.join(',')
      return if keys == @last_account_keys
      @last_account_keys = keys
      log_event('accountStatus: ' + JSON.generate(d))
    end

    def self.push_measure(cfg, key, tag, value)
      cfg[key] = {} unless cfg[key].is_a?(Hash)
      list = (cfg[key][tag] ||= [])
      list << value
      list.shift while list.size > 5
      cfg
    end

    # ------------------------------------------------------------ historial (compartido)
    def self.load_history
      data = read_json(history_path)
      data.is_a?(Array) ? data : []
    end

    def self.save_history(items)
      FileUtils.mkdir_p(config_dir)
      File.write(history_path, JSON.pretty_generate(items.first(HISTORY_MAX)), mode: 'w:UTF-8')
    rescue SystemCallError
      nil
    end

    def self.add_history(record)
      items = load_history.reject { |r| r['result'] == record['result'] }
      items.unshift(record)
      save_history(items)
      items
    end

    def self.update_history(result, fields)
      items = load_history
      rec = items.find { |r| r['result'] == result }
      if rec
        rec.merge!(fields)
        save_history(items)
      end
    end

    def self.remove_history(result)
      save_history(load_history.reject { |r| r['result'] == result })
    end

    # ------------------------------------------------------------ RunningHub
    class RHError < StandardError
      attr_reader :code
      def initialize(msg, code = nil)
        super(msg)
        @code = code
      end
    end

    # Una petición HTTP descrita como datos; el transporte (Sketchup::Http o Net::HTTP) la ejecuta.
    Request = Struct.new(:method, :url, :headers, :body, :timeout, :binary_response)

    def self.multipart(fields, file_field, file_path)
      boundary = '----RefineAIken' + SecureRandom.hex(12)
      name = File.basename(file_path)
      ext = File.extname(name).downcase
      ctype = ext == '.png' ? 'image/png' : 'image/jpeg'
      body = String.new(encoding: Encoding::BINARY)
      fields.each do |k, v|
        body << "--#{boundary}\r\nContent-Disposition: form-data; name=\"#{k}\"\r\n\r\n#{v}\r\n".b
      end
      body << "--#{boundary}\r\nContent-Disposition: form-data; name=\"#{file_field}\"; filename=\"#{name}\"\r\n".b
      body << "Content-Type: #{ctype}\r\n\r\n".b
      body << File.binread(file_path)
      body << "\r\n--#{boundary}--\r\n".b
      [body, 'multipart/form-data; boundary=' + boundary]
    end

    # Cliente asíncrono: cada llamada recibe un bloque |data, error|
    class Client
      FIELD_ES = { 'image' => 'imagen', 'text' => 'prompt', 'value' => 'resolución',
                   'seed' => 'variación', 'noise_seed' => 'variación' }.freeze

      attr_reader :api_key

      def initialize(api_key, base_url, transport)
        @api_key = api_key.to_s.strip
        @base = base_url.to_s.sub(%r{/+\z}, '')
        @transport = transport
        @v2_tasks = {}   # tareas lanzadas con la API v2 de AI Apps (se consultan con /openapi/v2/query)
      end

      def headers(extra = {})
        { 'Authorization' => 'Bearer ' + @api_key,
          'User-Agent' => "Refine-AI-ken/#{VERSION} (#{HOST})" }.merge(extra)
      end

      def self.parse(status, body)
        unless status.to_i == 200
          detail = begin
            j = JSON.parse(body.to_s.dup.force_encoding('UTF-8'))
            j.is_a?(Hash) ? (j['msg'] || j['message'] || j['error']).to_s : ''
          rescue JSON::ParserError
            ''
          end
          extra = detail.empty? ? '' : ": #{detail}"
          if [401, 403].include?(status.to_i)
            raise RHError.new("RunningHub rechazó la conexión (HTTP #{status}#{extra}). Si se repite, vuelve a pegar tu API key en Cuenta.", status.to_i)
          end
          raise RHError.new("RunningHub respondió HTTP #{status}#{extra}", status.to_i)
        end
        data = begin
          JSON.parse(body.to_s.dup.force_encoding('UTF-8'))
        rescue JSON::ParserError
          raise RHError, 'Respuesta no válida de RunningHub'
        end
        raise RHError, 'Respuesta no válida de RunningHub' unless data.is_a?(Hash)
        if data['code'] != 0
          code = data['code']
          msg = data['msg'] || 'error desconocido'
          hint = ERRORS_ES[code]
          text = hint ? "#{hint}  [#{msg} · código #{code}]" : "RunningHub: #{msg} (código #{code})"
          raise RHError.new(text, code)
        end
        data['data']
      end

      def run(req, &blk)
        @transport.perform(req) do |status, body, err|
          if err
            blk.call(nil, RHError.new("Sin conexión con RunningHub (#{err})"))
          else
            begin
              blk.call(Client.parse(status, body), nil)
            rescue RHError => e
              blk.call(nil, e)
            end
          end
        end
      end

      def post_json(path, payload, timeout = 60, &blk)
        body = JSON.generate(payload.merge('apiKey' => @api_key))
        run(Request.new(:post, @base + path, headers('Content-Type' => 'application/json'), body, timeout), &blk)
      end

      def upload_image(path, &blk)
        body, ctype = Refine.multipart([['apiKey', @api_key], ['fileType', 'input']], 'file', path)
        run(Request.new(:post, @base + '/task/openapi/upload', headers('Content-Type' => ctype), body, 180)) do |data, err|
          name = data.is_a?(Hash) ? data['fileName'] : nil
          if err
            blk.call(nil, err)
          elsif name.to_s.empty?
            blk.call(nil, RHError.new('RunningHub no devolvió el nombre del archivo subido'))
          else
            blk.call(name, nil)
          end
        end
      end

      def self.task_from(data)
        task_id = data.is_a?(Hash) ? data['taskId'] : nil
        raise RHError, 'RunningHub no devolvió un ID de tarea' if task_id.to_s.empty?
        warn = ''
        tips = data['promptTips']
        unless tips.to_s.empty?
          errs = begin
            (JSON.parse(tips)['node_errors'] || {})
          rescue JSON::ParserError, NoMethodError, TypeError
            {}
          end
          warn = 'Aviso: RunningHub reportó problemas en los nodos ' + errs.keys.join(', ') if errs.is_a?(Hash) && !errs.empty?
        end
        [task_id.to_s, warn]
      end

      def create_task(workflow_id, nodes, &blk)
        post_json('/task/openapi/create', { 'workflowId' => workflow_id.to_s.strip, 'nodeInfoList' => nodes }) do |data, err|
          next blk.call(nil, nil, err) if err
          begin
            tid, warn = Client.task_from(data)
            blk.call(tid, warn, nil)
          rescue RHError => e
            blk.call(nil, nil, e)
          end
        end
      end

      # AI App: la API v2 de AI Apps (la que usa el Playground de RunningHub); si no la encuentra, la ruta clásica
      def run_app(app_id, nodes, &blk)
        not_found = ->(e) { e && [nil, 901, 404].include?(e.code) }
        run_app_v2(app_id, nodes) do |tid, warn, err|
          next blk.call(tid, warn, err) unless not_found.call(err)
          run_app_classic(app_id, nodes) do |tid2, warn2, err2|
            not_found.call(err2) ? blk.call(nil, nil, err) : blk.call(tid2, warn2, err2)
          end
        end
      end

      # La API v2 responde el objeto directo y los errores en errorCode / errorMessage
      def self.parse_v2(status, body)
        raise RHError.new("RunningHub respondió HTTP #{status}", status.to_i) unless status.to_i == 200
        data = begin
          JSON.parse(body.to_s.dup.force_encoding('UTF-8'))
        rescue JSON::ParserError
          raise RHError, 'Respuesta no válida de RunningHub'
        end
        raise RHError, 'Respuesta no válida de RunningHub' unless data.is_a?(Hash)
        return Client.parse(status, body) || {} if data.key?('code') && !data.key?('taskId')
        ec = data['errorCode'].to_s.strip
        unless ec.empty? || ec == '0'
          code = ec =~ /\A\d+\z/ ? ec.to_i : nil
          msg = data['errorMessage'] || 'error desconocido'
          hint = ERRORS_ES[code]
          raise RHError.new(hint ? "#{hint}  [#{msg} · código #{ec}]" : "RunningHub: #{msg} (código #{ec})", code)
        end
        data
      end

      def post_v2(path, payload, timeout = 60, &blk)
        req = Request.new(:post, @base + path, headers('Content-Type' => 'application/json'), JSON.generate(payload), timeout)
        @transport.perform(req) do |status, body, err|
          if err
            blk.call(nil, RHError.new("Sin conexión con RunningHub (#{err})"))
          else
            begin
              blk.call(Client.parse_v2(status, body), nil)
            rescue RHError => e
              blk.call(nil, e)
            end
          end
        end
      end

      def run_app_v2(app_id, nodes, &blk)
        # mismo formato que el Playground: cada campo con "description" y los valores como texto
        list = nodes.map { |n| { 'nodeId' => n['nodeId'].to_s, 'fieldName' => n['fieldName'].to_s, 'fieldValue' => n['fieldValue'].to_s, 'description' => nil } }
        body = { 'nodeInfoList' => list, 'instanceType' => 'default', 'usePersonalQueue' => 'false' }
        post_v2('/openapi/v2/run/ai-app/' + URI.encode_www_form_component(app_id.to_s.strip), body) do |data, err|
          if err
            Refine.log_event("AI App v2 #{app_id.to_s.strip} · enviado #{JSON.generate(body)[0, 900]} · error #{err.message[0, 600]}")
            next blk.call(nil, nil, err)
          end
          begin
            tid, warn = Client.task_from(data)
            @v2_tasks[tid] = true
            blk.call(tid, warn, nil)
          rescue RHError => e
            blk.call(nil, nil, e)
          end
        end
      end

      def v2?(task_id)
        @v2_tasks.key?(task_id.to_s)
      end

      def query_v2(task_id, &blk)
        post_v2('/openapi/v2/query', { 'taskId' => task_id.to_s }) { |data, err| blk.call(data.is_a?(Hash) ? data : {}, err) }
      end

      def run_app_classic(app_id, nodes, &blk)
        wid = app_id.to_s.strip
        post_json('/task/openapi/ai-app/run', { 'webappId' => (wid =~ /\A\d+\z/ ? wid.to_i : wid), 'nodeInfoList' => nodes }) do |data, err|
          next blk.call(nil, nil, err) if err
          begin
            tid, warn = Client.task_from(data)
            blk.call(tid, warn, nil)
          rescue RHError => e
            blk.call(nil, nil, e)
          end
        end
      end

      # Campos que una AI App deja cambiar: [[nodeId, fieldName], ...]
      def app_fields(app_id, &blk)
        q = "apiKey=#{URI.encode_www_form_component(@api_key)}&webappId=#{URI.encode_www_form_component(app_id.to_s.strip)}"
        run(Request.new(:get, @base + '/api/webapp/apiCallDemo?' + q, headers, nil, 20)) do |data, err|
          items = data.is_a?(Hash) ? (data['nodeInfoList'] || []) : []
          blk.call(items.select { |i| i.is_a?(Hash) }.map { |i| [i['nodeId'].to_s, i['fieldName'].to_s] }, err)
        end
      end

      def workflow_node_ids(workflow_id, &blk)
        post_json('/api/openapi/getJsonApiFormat', { 'workflowId' => workflow_id.to_s.strip }, 20) do |data, err|
          next blk.call(nil, err) if err
          prompt = data.is_a?(Hash) ? data['prompt'] : nil
          prompt = (JSON.parse(prompt) rescue nil) if prompt.is_a?(String)
          blk.call(prompt.is_a?(Hash) ? prompt.keys.map(&:to_s) : [], nil)
        end
      end

      def task_status(task_id, &blk)
        if v2?(task_id)
          return query_v2(task_id) { |q, err| err ? blk.call(nil, err) : blk.call((q['status'].to_s.empty? ? 'FAILED' : q['status']).to_s.upcase, nil) }
        end
        post_json('/task/openapi/status', { 'taskId' => task_id }) do |data, err|
          next blk.call(nil, err) if err
          data = (data['taskStatus'] || data['status']) if data.is_a?(Hash)
          blk.call((data || 'FAILED').to_s.upcase, nil)
        end
      end

      # Motivo del fallo: RunningHub lo devuelve en /outputs (código 805, data.failedReason)
      def task_failure(task_id, &blk)
        if v2?(task_id)
          return query_v2(task_id) do |q, err|
            next blk.call('exception_message' => err.message) if err
            r = q['failedReason']
            r = (JSON.parse(r) rescue { 'exception_message' => r }) if r.is_a?(String)
            blk.call(r.is_a?(Hash) && !r.empty? ? r : { 'raw' => JSON.generate(q)[0, 3000] })
          end
        end
        body = JSON.generate('taskId' => task_id, 'apiKey' => @api_key)
        req = Request.new(:post, @base + '/task/openapi/outputs', headers('Content-Type' => 'application/json'), body, 30)
        @transport.perform(req) do |_status, resp, err|
          reason = {}
          obj = err ? nil : (JSON.parse(resp.to_s.dup.force_encoding('UTF-8')) rescue nil)
          if obj.is_a?(Hash)
            data = obj['data']
            r = data.is_a?(Hash) ? data['failedReason'] : nil
            r = (JSON.parse(r) rescue { 'exception_message' => r }) if r.is_a?(String)
            reason = r if r.is_a?(Hash)
            if reason.empty? && obj['code'] && obj['code'] != 0
              reason = { 'exception_message' => "#{obj['msg']} (código #{obj['code']})" }
            end
            reason['raw'] = JSON.generate(obj)[0, 3000] unless reason['node_id'] || reason['node_name']
          end
          blk.call(reason)
        end
      end

      def task_outputs(task_id, &blk)
        if v2?(task_id)
          return query_v2(task_id) do |q, err|
            outs = (q['results'] || []).select { |x| x.is_a?(Hash) }.map do |x|
              url = (x['url'] || x['outputUrl']).to_s
              type = x['outputType'].to_s
              type = File.extname(url.split('?').first.to_s).delete('.') if type.empty?
              { 'fileUrl' => url, 'fileType' => type.empty? ? 'png' : type, 'nodeId' => x['nodeId'].to_s }
            end
            blk.call(outs, err)
          end
        end
        post_json('/task/openapi/outputs', { 'taskId' => task_id }) do |data, err|
          blk.call(data.is_a?(Array) ? data : [], err)
        end
      end

      def account_status(&blk)
        post_json('/uc/openapi/accountStatus', { 'apikey' => @api_key }, 20) do |data, err|
          Refine.log_account(data) if !err && data.is_a?(Hash)
          blk.call(data.is_a?(Hash) ? data : {}, err)
        end
      end

      def cancel_task(task_id)
        post_json('/task/openapi/cancel', { 'taskId' => task_id }, 15) { |_d, _e| nil }
      end

      def download(url, dest, &blk)
        req = Request.new(:get, url, { 'User-Agent' => "Refine-AI-ken/#{VERSION} (#{HOST})" }, nil, 300, true)
        @transport.perform(req) do |status, body, err|
          if err || status.to_i != 200 || body.nil? || body.empty?
            blk.call(nil, RHError.new("No se pudo descargar el resultado (#{err || "HTTP #{status}"})"))
          else
            begin
              File.binwrite(dest, body)
              blk.call(dest, nil)
            rescue SystemCallError => e
              blk.call(nil, RHError.new("No se pudo guardar el resultado (#{e.message})"))
            end
          end
        end
      end
    end

    # Texto corto y claro para el motivo de fallo de RunningHub
    def self.describe_failure(reason, cfg = {})
      reason ||= {}
      msg = reason['exception_message'].to_s.strip
      kind = reason['exception_type'].to_s.strip
      node = (reason['node_name'] || reason['node_type']).to_s.strip
      nid = reason['node_id'].to_s.strip
      low = "#{msg} #{kind}".downcase
      first = msg.lines.first.to_s.strip
      first = first[0, 217] + '…' if first.length > 220
      hint = if low.include?('out of memory') || low.include?('outofmemory') || low.include?('allocation on device')
               'La máquina de RunningHub se quedó sin memoria: prueba en 1K o 2K.'
             elsif low.include?('cannot identify image') || low.include?('invalid image') || low.include?('truncated')
               'No se pudo leer una de las imágenes subidas: vuelve a capturar o usa un PNG/JPG.'
             elsif low.include?('no such file or directory')
               'El flujo guardado apunta a una imagen que no existe: ábrelo en RunningHub, sube una imagen en ese nodo, guárdalo y córrelo una vez.'
             elsif low.include?('value not in list') || low.include?('required input is missing') || low.include?('failed validation')
               'Un nodo del flujo pide un modelo o archivo que no está disponible: ábrelo en RunningHub y córrelo una vez.'
             elsif !nid.empty? && nid == cfg['node_site'].to_s
               'Falló la parte de la foto del lugar del flujo.'
             else
               ''
             end
      where = (nid.empty? && node.empty?) ? '' : "Falló el nodo #{nid}#{node.empty? ? '' : " (#{node})"}"
      parts = [where, first].reject(&:empty?)
      text = parts.empty? ? 'La tarea falló en RunningHub (no dio el motivo).' : parts.join(': ')
      text += '.' unless text.end_with?('.', '…')
      hint.empty? ? text : "#{text} #{hint}"
    end

    # Registro local para diagnosticar (~/.refine_ai_ken/registro.txt, compartido con 3ds Max y Revit)
    def self.log_event(text)
      FileUtils.mkdir_p(config_dir)
      path = File.join(config_dir, 'registro.txt')
      File.rename(path, path + '.old') if File.file?(path) && File.size(path) > 512 * 1024
      File.open(path, 'a:UTF-8') { |f| f.puts("[#{Time.now.strftime('%Y-%m-%dT%H:%M:%S')}] [SketchUp] #{text}") }
    rescue StandardError
      nil
    end

    def self.pick_output(outputs, save_node)
      images = outputs.select do |o|
        o.is_a?(Hash) && !o['fileUrl'].to_s.empty? &&
          %w[png jpg jpeg webp].include?((o['fileType'] || 'png').to_s.downcase)
      end
      images.find { |o| o['nodeId'].to_s == save_node.to_s } || images.last
    end

    # Deja solo los campos que una AI App permite cambiar (modo opcional)
    def self.fit_to_app(nodes, exposed)
      return [nodes.dup, []] if exposed.nil? || exposed.empty?
      ex = exposed.map { |n, f| [n.to_s, f.to_s] }
      out = []
      skipped = []
      nodes.each do |item|
        key = [item['nodeId'].to_s, item['fieldName']]
        if ex.include?(key)
          out << item
          next
        end
        same = ex.select { |_n, f| f == item['fieldName'] }.map(&:first)
        if same.size == 1 && out.none? { |o| o['nodeId'].to_s == same[0] && o['fieldName'] == item['fieldName'] } &&
           nodes.none? { |n| [n['nodeId'].to_s, n['fieldName']] == [same[0], item['fieldName']] }
          out << item.merge('nodeId' => same[0])
        else
          skipped << Client::FIELD_ES.fetch(item['fieldName'], item['fieldName'])
        end
      end
      [out, skipped.uniq]
    end

    # ------------------------------------------------------------ trabajo de render
    # Máquina de estados asíncrona: no bloquea SketchUp. El "scheduler" programa
    # pasos futuros (UI.start_timer en SketchUp) y el transporte hace las llamadas.
    class Job
      attr_reader :task_id, :queue_secs, :run_secs, :coins_before, :note, :state, :seed, :result, :failure, :sent_nodes

      # listener: objeto con on_progress(text), on_phase(state, q, r), on_done(path), on_fail(msg)
      def initialize(cfg, opts)
        @cfg = cfg
        @image = opts[:image]
        @prompt = opts[:prompt]
        @scale = opts[:scale]
        @dest = opts[:dest]
        @seed = opts[:seed].to_i
        @site_path = opts[:site_path]
        @site_real = opts[:site_real] ? true : false
        @scheduler = opts[:scheduler]
        @listener = opts[:listener]
        @client = Client.new(cfg['api_key'], cfg['base_url'], opts[:transport])
        @queue_secs = 0.0
        @run_secs = 0.0
        @note = ''
        @warn = ''
        @state = :idle
        @cancel = false
        @finished = false
      end

      def clock
        Process.clock_gettime(Process::CLOCK_MONOTONIC)
      end

      def running?
        !@finished && @state != :idle
      end

      def cancel
        @cancel = true
        @client.cancel_task(@task_id) if @task_id
        fail_with('Cancelado')
      end

      def start
        @state = :account
        @client.account_status do |d, err|
          @coins_before = err ? nil : Refine.parse_credits(d)
          upload_main
        end
      end

      private

      def alive?
        !@cancel && !@finished
      end

      def progress(text)
        @listener.on_progress(text) if alive?
      end

      def fail_with(msg)
        return if @finished
        @finished = true
        @state = :failed
        @listener.on_fail(msg)
      end

      def guard(err)
        return false unless alive?
        if err
          fail_with(err.message)
          return false
        end
        true
      end

      def upload_main
        return unless alive?
        @state = :upload
        progress('Subiendo imagen…')
        @client.upload_image(@image) do |name, err|
          next unless guard(err)
          @file_name = name
          upload_site
        end
      end

      # con AI App configurada se usa la app; si se dejó vacía, el flujo propio por Workflow ID
      def app_id
        @cfg['app_id'].to_s.strip
      end

      def upload_site
        send_site = @site_path && !@cfg['node_site'].to_s.empty?   # sin_foto.png = sin foto; si la app no lo expone, se quita
        return build_nodes unless send_site
        progress('Subiendo foto del lugar…')
        @client.upload_image(@site_path) do |name, err|
          next unless guard(err)
          @site_name = name
          build_nodes
        end
      end

      def build_nodes
        return unless alive?
        c = @cfg
        nodes = [
          { 'nodeId' => c['node_image'].to_s, 'fieldName' => 'image', 'fieldValue' => @file_name },
          { 'nodeId' => c['node_prompt'].to_s, 'fieldName' => 'text', 'fieldValue' => @prompt },
          { 'nodeId' => c['node_scale'].to_s, 'fieldName' => 'value', 'fieldValue' => @scale.to_s }
        ]
        nodes << { 'nodeId' => c['node_seed'].to_s, 'fieldName' => 'seed', 'fieldValue' => @seed.to_s } unless c['node_seed'].to_s.empty?
        unless c['node_seed_refine'].to_s.empty?
          nodes << { 'nodeId' => c['node_seed_refine'].to_s, 'fieldName' => 'noise_seed', 'fieldValue' => @seed.to_s }
        end
        nodes << { 'nodeId' => c['node_site'].to_s, 'fieldName' => 'image', 'fieldValue' => @site_name } if @site_name
        @nodes = nodes
        progress('Enviando al flujo…')
        if app_id.empty?
          @client.workflow_node_ids(c['workflow_id']) do |ids, err|
            next unless alive?
            ids = [] if err
            unless ids.empty?
              unless ids.include?(c['node_image'].to_s) && ids.include?(c['node_prompt'].to_s)
                next fail_with("Ese Workflow ID no es el flujo de Refine AI.ken (no tiene los nodos #{c['node_image']} y #{c['node_prompt']}). " \
                               'Revisa el ID en Cuenta.')
              end
              missing = @nodes.reject { |n| ids.include?(n['nodeId'].to_s) }
              @nodes = @nodes.select { |n| ids.include?(n['nodeId'].to_s) }
              if @site_real && missing.any? { |n| n['nodeId'].to_s == c['node_site'].to_s }
                @note = 'Tu flujo no tiene el nodo de foto del lugar: se generó sin ella. Sube el flujo nuevo.'
              end
            end
            @submit_start = clock
            submit
          end
        else
          @client.app_fields(app_id) { |exposed, _err| fit_and_submit(exposed || []) if alive? }
        end
      end

      def fit_and_submit(exposed)
        # sin la lista de campos de la app: no se manda la 2.ª variación (la app suele no exponerla)
        @nodes = @nodes.reject { |n| n['nodeId'].to_s == @cfg['node_seed_refine'].to_s } if exposed.empty?
        @nodes, skipped = Refine.fit_to_app(@nodes, exposed)
        skipped.delete('variación') if @nodes.any? { |n| n['fieldName'] == 'seed' }
        return fail_with('La AI App no permite cambiar la imagen de entrada.') if @nodes.none? { |n| n['fieldName'] == 'image' }
        @note = "La AI App no permite cambiar: #{skipped.join(', ')} (se usa lo que tiene guardado)." unless skipped.empty?
        @submit_start = clock
        submit
      end

      def limit
        @cfg['timeout_minutes'].to_f * 60
      end

      def submit
        return unless alive?
        @state = :submit
        cb = lambda do |tid, warn, err|
          next unless alive?
          if err && QUEUE_FULL_CODES.include?(err.code)
            elapsed = clock - @submit_start
            next fail_with("Tu cola de RunningHub siguió llena durante #{(limit / 60).to_i} min") if elapsed > limit
            @listener.on_phase('WAIT_SLOT', elapsed.to_i, 0)
            progress("Tu cola de RunningHub está llena (otra tarea en curso). Reintento en 30 s…  #{Refine.fmt_secs(elapsed)}")
            next @scheduler.after(30) { submit }
          end
          next unless guard(err)
          @task_id = tid
          @sent_nodes = @nodes.map { |n| n['nodeId'].to_s }
          Refine.log_event("Tarea #{tid} creada · #{app_id.empty? ? 'flujo ' + @cfg['workflow_id'].to_s : 'app ' + app_id} · nodos " +
                           @nodes.map { |n| "#{n['nodeId']}=#{n['fieldName'] == 'image' ? n['fieldValue'] : n['fieldName']}" }.join(', '))
          @warn = [@note, warn].reject { |x| x.to_s.empty? }.join(' ')
          progress(@warn) unless @warn.empty?
          @status = 'QUEUED'
          @last = clock
          poll
        end
        if app_id.empty?
          @client.create_task(@cfg['workflow_id'], @nodes, &cb)
        else
          @client.run_app(app_id, @nodes, &cb)
        end
      end

      def poll
        return unless alive?
        @state = :poll
        @client.task_status(@task_id) do |status, err|
          next unless alive?
          if err
            status = STILL_WORKING_CODES[err.code] || 'RETRY'
            progress("Reintentando… (#{err.message})") if status == 'RETRY'
          end
          now = clock
          @queue_secs += now - @last if status == 'QUEUED'
          @run_secs += now - @last if status == 'RUNNING'
          @last = now
          case status
          when 'SUCCESS' then next fetch_outputs
          when 'FAILED'
            next @client.task_failure(@task_id) do |reason|
              @failure = reason.merge('task_id' => @task_id)
              Refine.log_event("Tarea #{@task_id} FALLÓ: #{JSON.generate(reason)[0, 4000]}")
              fail_with(Refine.describe_failure(reason, @cfg))
            end
          end
          if @run_secs > limit || @queue_secs > [limit, 3600].max
            next fail_with("Se superó el tiempo de espera (#{Refine.fmt_secs(@queue_secs)} en cola, #{Refine.fmt_secs(@run_secs)} generando)")
          end
          if status != 'RETRY'
            @listener.on_phase(status, @queue_secs.to_i, @run_secs.to_i)
            secs = status == 'QUEUED' ? @queue_secs : @run_secs
            line = "#{STATUS_ES.fetch(status, status)}  #{Refine.fmt_secs(secs)}"
            progress(@warn.empty? ? line : "#{line}\n#{@warn}")
          end
          @scheduler.after([@cfg['poll_seconds'].to_i, 2].max) { poll }
        end
      end

      def fetch_outputs
        @state = :download
        progress('Descargando resultado…')
        @client.task_outputs(@task_id) do |outs, err|
          next unless guard(err)
          out = Refine.pick_output(outs, @cfg['node_save'])
          next fail_with('La tarea terminó pero no devolvió ninguna imagen' + (@warn.empty? ? '' : '. ' + @warn)) unless out
          ext = File.extname(out['fileUrl'].split('?').first)
          ext = '.png' if ext.empty?
          dest = @dest.sub(/\.[^.\\\/]+\z/, '') + ext
          @client.download(out['fileUrl'], dest) do |path, derr|
            next unless guard(derr)
            @finished = true
            @state = :done
            @result = path
            @listener.on_phase('DONE', @queue_secs.to_i, @run_secs.to_i)
            @listener.on_done(path)
          end
        end
      end
    end
  end
end
