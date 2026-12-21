# encoding: UTF-8
# Captura de la vista activa de SketchUp para Refine AI.ken.
# Apaga temporalmente sombras, ejes/guías/textos y aristas, exporta la vista y deja todo como estaba.

module AIken
  module Refine
    module Capture
      CLEAN_KEYS = {
        'DisplaySketchAxes' => false, 'HideConstructionGeometry' => true, 'DisplayText' => false,
        'DisplayDims' => false, 'DisplaySectionPlanes' => false, 'DisplayInstanceAxes' => false
      }.freeze
      EDGE_KEYS = {
        'EdgeDisplayMode' => 0, 'DrawSilhouettes' => false, 'DrawDepthQue' => false, 'DrawLineEnds' => false,
        'ExtendLines' => false, 'JitterEdges' => false, 'DrawBackEdges' => false
      }.freeze

      # opts: 'no_shadows', 'clean', 'no_edges' (true/false), 'long_side' (px)
      def self.capture(path, opts = {})
        model = ::Sketchup.active_model
        raise RHError, 'No hay un modelo abierto.' unless model
        view = model.active_view
        ro = model.rendering_options
        si = model.shadow_info
        keys = ro.respond_to?(:keys) ? ro.keys : []
        saved_ro = {}
        saved_si = {}
        selection = model.selection.to_a
        model.start_operation('Refine AI.ken · captura', true)
        begin
          set = lambda do |hash|
            hash.each do |k, v|
              next unless keys.include?(k)
              saved_ro[k] = ro[k] unless saved_ro.key?(k)
              ro[k] = v
            end
          end
          if opts['no_shadows']
            saved_si['DisplayShadows'] = si['DisplayShadows']
            si['DisplayShadows'] = false
          end
          set.call(CLEAN_KEYS) if opts['clean']
          set.call(EDGE_KEYS) if opts['no_edges']
          model.selection.clear unless selection.empty?
          long = [[(opts['long_side'] || 2048).to_i, 512].max, 8000].min
          vw = view.vpwidth.to_f
          vh = view.vpheight.to_f
          if vw >= vh
            w = long
            h = (long * vh / vw).round
          else
            h = long
            w = (long * vw / vh).round
          end
          File.delete(path) if File.exist?(path)
          ok = view.write_image(filename: path, width: w, height: h, antialias: true, transparent: false)
          raise RHError, 'SketchUp no pudo exportar la vista.' unless ok && File.file?(path)
        ensure
          saved_ro.each do |k, v|
            begin
              ro[k] = v
            rescue StandardError
              nil
            end
          end
          saved_si.each { |k, v| si[k] = v }
          model.abort_operation
          model.selection.add(selection) unless selection.empty?
          view.invalidate
        end
        path
      end
    end

    # Reduce el peso si RunningHub no la aceptaría (~10 MB): la guarda como JPG
    def self.shrink_if_needed(path)
      return path if File.size(path) <= MAX_UPLOAD_BYTES
      if defined?(::Sketchup::ImageRep)
        out = File.join(tmp_dir, "refine_upload_#{SecureRandom.hex(4)}.jpg")
        rep = ::Sketchup::ImageRep.new(path)
        rep.save_file(out)
        return out if File.file?(out) && File.size(out) <= MAX_UPLOAD_BYTES
      end
      raise RHError, 'La imagen es demasiado pesada para subirla (máx. ~10 MB). Expórtala como JPG.'
    end

    # Imagen gris de 64 px: le dice al flujo que no hay foto del lugar (esa rama se apaga sola)
    def self.no_site_image
      src = File.join(PLUGIN_DIR, 'flow', 'sin_foto.png')
      dst = File.join(tmp_dir, 'sin_foto.png')
      FileUtils.cp(src, dst) unless File.file?(dst) && File.size(dst) == File.size(src)
      dst
    end
  end
end
