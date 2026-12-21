# encoding: UTF-8
# Refine AI.ken para SketchUp · convierte la vista en un render con IA (RunningHub)
require 'sketchup.rb'
require 'extensions.rb'

module AIken
  module Refine
    PLUGIN_ID = 'refine_ai_ken'.freeze unless const_defined?(:PLUGIN_ID)
    PLUGIN_DIR = File.join(File.dirname(__FILE__.dup.force_encoding('UTF-8')), PLUGIN_ID).freeze unless const_defined?(:PLUGIN_DIR)

    unless file_loaded?(__FILE__)
      ext = SketchupExtension.new('Refine AI.ken', File.join(PLUGIN_ID, 'main'))
      ext.description = 'Render con IA desde SketchUp: captura la vista y la envía a tu flujo de ComfyUI en RunningHub ' \
                        '(contextos, hora del día y foto del lugar).'
      ext.version = '0.9.19'
      ext.creator = 'AI.ken'
      ext.copyright = '© 2026 AI.ken'
      Sketchup.register_extension(ext, true)
      file_loaded(__FILE__)
    end
  end
end
