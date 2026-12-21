# encoding: UTF-8
# Transportes HTTP para el núcleo de Refine AI.ken.
#
# - HttpTransport: Sketchup::Http::Request (asíncrono, usa la red y los certificados de SketchUp).
# - NetTransport:  Net::HTTP en un hilo; el resultado vuelve al hilo principal con un temporizador.
# - AutoTransport: usa Sketchup::Http y, si falla la conexión, reintenta una vez con Net::HTTP.

require 'net/http'
require 'uri'
require 'openssl'

module AIken
  module Refine
    # Programa bloques en el hilo principal (UI.start_timer en SketchUp)
    class SuScheduler
      def after(seconds, &blk)
        ::UI.start_timer(seconds.to_f, false) do
          begin
            blk.call
          rescue StandardError => e
            Refine.log_error(e)
          end
        end
      end
    end

    def self.log_http(via, req, status, body)
      url = req.url.to_s.sub(/apiKey=[^&]+/, 'apiKey=***')
      puts "[Refine AI.ken] HTTP #{status} (#{via}) #{url} · #{body.to_s.force_encoding('UTF-8').scrub[0, 200]}"
    end

    def self.log_error(e)
      puts "[Refine AI.ken] #{e.class}: #{e.message}\n  #{(e.backtrace || []).first(6).join("\n  ")}"
    end

    class NetTransport
      # scheduler: para devolver el resultado en el hilo principal; nil = síncrono (pruebas)
      def initialize(scheduler = nil)
        @scheduler = scheduler
        @pending = []
        @pumping = false
      end

      # Certificados raíz de Windows exportados una vez (si el Ruby de SketchUp no trae los suyos)
      def self.windows_roots
        return @roots if defined?(@roots)
        @roots = nil
        return nil unless RUBY_PLATFORM =~ /mswin|mingw|cygwin/
        out = File.join(Refine.tmp_dir, 'ca_roots.pem')
        unless File.file?(out) && File.size(out) > 1000
          ps = "$o=New-Object System.Text.StringBuilder; Get-ChildItem Cert:\\LocalMachine\\Root,Cert:\\CurrentUser\\Root | " \
               "ForEach-Object { [void]$o.AppendLine('-----BEGIN CERTIFICATE-----'); " \
               "[void]$o.AppendLine([Convert]::ToBase64String($_.RawData,'InsertLineBreaks')); [void]$o.AppendLine('-----END CERTIFICATE-----') }; " \
               "[IO.File]::WriteAllText('#{out.tr('/', '\\')}', $o.ToString())"
          enc = [ps.encode('UTF-16LE')].pack('m0')
          system("powershell.exe -NoProfile -NonInteractive -WindowStyle Hidden -EncodedCommand #{enc}")
        end
        @roots = File.file?(out) && File.size(out) > 1000 ? out : nil
      end

      def self.call(req, ca_file = nil)
        uri = URI.parse(req.url)
        http = Net::HTTP.new(uri.host, uri.port)
        http.use_ssl = uri.scheme == 'https'
        if http.use_ssl?
          http.verify_mode = OpenSSL::SSL::VERIFY_PEER
          if ca_file
            http.ca_file = ca_file
          else
            store = OpenSSL::X509::Store.new
            store.set_default_paths
            http.cert_store = store
          end
        end
        http.open_timeout = 20
        http.read_timeout = (req.timeout || 60).to_i
        http.write_timeout = (req.timeout || 60).to_i if http.respond_to?(:write_timeout=)
        klass = req.method == :get ? Net::HTTP::Get : Net::HTTP::Post
        r = klass.new(uri.request_uri)
        (req.headers || {}).each { |k, v| r[k] = v }
        r.body = req.body if req.body
        res = http.request(r)
        [res.code.to_i, res.body.to_s.b, nil]
      rescue OpenSSL::SSL::SSLError => e
        # sin certificados en el Ruby de SketchUp: reintenta con los de Windows (sin desactivar la verificación)
        roots = ca_file.nil? ? windows_roots : nil
        return call(req, roots) if roots
        [nil, nil, "SSL: #{e.message}"]
      rescue StandardError => e
        [nil, nil, e.message]
      end

      def perform(req, &blk)
        return blk.call(*NetTransport.call(req)) unless @scheduler
        item = { thread: Thread.new { NetTransport.call(req) }, cb: blk }
        @pending << item
        pump
      end

      private

      # SketchUp solo deja correr hilos de Ruby mientras Ruby está activo: el temporizador los mueve
      def pump
        return if @pumping
        @pumping = true
        @scheduler.after(0.05) do
          @pumping = false
          sleep(0.02)
          done = @pending.reject { |i| i[:thread].alive? }
          @pending -= done
          done.each { |i| i[:cb].call(*i[:thread].value) }
          pump unless @pending.empty?
        end
      end
    end

    class HttpTransport
      def initialize(scheduler)
        @scheduler = scheduler
        @live = {}   # Sketchup::Http::Request debe seguir referenciado hasta que responda
      end

      def perform(req, &blk)
        method = req.method == :get ? ::Sketchup::Http::GET : ::Sketchup::Http::POST
        r = ::Sketchup::Http::Request.new(req.url, method)
        r.headers = req.headers || {}
        r.body = req.body if req.body
        key = r.object_id
        @live[key] = r
        done = false
        finish = lambda do |status, body, err|
          next if done
          done = true
          @live.delete(key)
          blk.call(status, body, err)
        end
        r.start do |_request, response|
          if response.nil? || response.status_code.to_i == 0
            finish.call(nil, nil, 'sin respuesta')
          else
            finish.call(response.status_code.to_i, response.body.to_s, nil)
          end
        end
        # vigilancia de tiempo: Sketchup::Http no tiene timeout propio
        @scheduler.after((req.timeout || 60).to_i + 5) do
          unless done
            begin
              r.cancel
            rescue StandardError
              nil
            end
            finish.call(nil, nil, 'tiempo de espera agotado')
          end
        end
      rescue StandardError => e
        blk.call(nil, nil, e.message)
      end
    end

    # Net::HTTP primero (igual que el plugin de 3ds Max). Sketchup::Http solo si Net::HTTP no logra conectarse.
    class AutoTransport
      def initialize(scheduler)
        @http = defined?(::Sketchup::Http::Request) ? HttpTransport.new(scheduler) : nil
        @net = NetTransport.new(scheduler)
      end

      def perform(req, &blk)
        @net.perform(req) do |status, body, err|
          if (err || status.nil?) && @http
            puts "[Refine AI.ken] Net::HTTP no conectó (#{err}); pruebo con Sketchup::Http"
            @http.perform(req) do |s2, b2, e2|
              Refine.log_http('Sketchup::Http', req, s2, b2) if s2 && s2 != 200
              blk.call(s2, b2, e2)
            end
          else
            Refine.log_http('Net::HTTP', req, status, body) if status && status != 200
            blk.call(status, body, err)
          end
        end
      end
    end
  end
end
