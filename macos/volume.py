# Settings read by dmgbuild. Finder handles copy, replacement and ejection.
import os

app = defines['app']
files = [app]
symlinks = {'Applications': '/Applications'}
format = 'UDZO'
filesystem = 'HFS+'
icon = os.path.join(app,'Contents','Resources','Sona.icns')
window_rect = ((180,160),(600,362))
default_view = 'icon-view'
show_status_bar = False
show_tab_view = False
show_toolbar = False
show_pathbar = False
show_sidebar = False
icon_locations = {'Sona.app': (156,174), 'Applications': (444,174)}
text_size = 13
icon_size = 104
background = os.path.join(os.path.dirname(app),'Finder.png')
