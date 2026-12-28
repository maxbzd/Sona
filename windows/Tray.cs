using System.Drawing;
using System.Windows.Forms;

namespace Sona {
    sealed partial class Player {
        sealed class MenuColors : ProfessionalColorTable {
            static readonly Color line=Color.FromArgb(53,53,53);
            public override Color ToolStripDropDownBackground => Color.FromArgb(20,20,20);
            public override Color MenuBorder => line;
            public override Color MenuItemBorder => MenuItemSelected;
            public override Color MenuItemSelected => Color.FromArgb(49,49,49);
            public override Color SeparatorDark => line;
            public override Color SeparatorLight => line;
        }
        static ContextMenuStrip CreateMenu() {
            var menu=new ContextMenuStrip { ShowImageMargin=false };
            if(!SystemInformation.HighContrast) {
                menu.Renderer=new ToolStripProfessionalRenderer(new MenuColors()) { RoundedEdges=false };
                menu.ForeColor=Color.WhiteSmoke;
                menu.ItemAdded+=(_,e)=>{
                    if(e.Item is ToolStripMenuItem)e.Item.Padding=new Padding(4,5,12,5);
                };
            }
            return menu;
        }
    }
}
