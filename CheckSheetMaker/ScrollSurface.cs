using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CheckSheetMaker
{
    // 기본 컨트롤이 휠, 키보드, 선택 영역을 관리하고 두 막대는 현재 스크롤 범위를 표시한다.
    internal sealed class ScrollSurface : Panel
    {
        readonly Control content;
        readonly ScrollTrack vertical;
        readonly ScrollTrack horizontal;
        readonly Panel viewport = new Panel { BackColor = Theme.Surface };
        readonly Panel corner = new Panel { BackColor = Theme.Surface };
        readonly Timer refresh = new Timer { Interval = 60 };

        public static Control Wrap(Control content)
        {
            return SystemInformation.HighContrast ? content : (Control)new ScrollSurface(content);
        }

        ScrollSurface(Control content)
        {
            this.content = content;
            Dock = DockStyle.Fill;
            BackColor = Theme.Surface;
            vertical = new ScrollTrack(content, true);
            horizontal = new ScrollTrack(content, false);
            // 기본 스크롤바 영역은 잘라내되 원본 컨트롤의 스크롤 범위는 유지한다.
            content.Dock=DockStyle.None;
            viewport.Controls.Add(content);
            Controls.AddRange(new Control[] { viewport, vertical, horizontal, corner });
            SizeChanged+=(s,e)=>content.Size=ClientSize;
            content.Size=ClientSize;
            HandleCreated += (s,e) => refresh.Enabled=Visible;
            HandleDestroyed += (s,e) => refresh.Stop();
            refresh.Tick += (s, e) => SyncBars();
            VisibleChanged += (s, e) =>
            {
                refresh.Enabled = Visible;
                SyncBars();
            };
        }

        void SyncBars()
        {
            if (!IsHandleCreated || !Visible || !content.IsHandleCreated || IsDisposed || Disposing) return;
            int width = vertical.Sync() ? SystemInformation.VerticalScrollBarWidth : 0;
            int height = horizontal.Sync() ? SystemInformation.HorizontalScrollBarHeight : 0;
            int right = Math.Max(0, ClientSize.Width - width);
            int bottom = Math.Max(0, ClientSize.Height - height);
            viewport.Bounds = new Rectangle(0,0,right,bottom);
            vertical.Bounds = new Rectangle(right, 0, width, bottom);
            horizontal.Bounds = new Rectangle(0, bottom, right, height);
            corner.Bounds = new Rectangle(right, bottom, width, height);
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) refresh.Dispose();
        }

        sealed class ScrollTrack : Control
        {
            readonly Control owner;
            readonly bool vertical;
            readonly ScrollBar gridBar;
            int position, limit, page;
            bool hover, dragging;
            int grabOffset;
            int Length => vertical ? Height : Width;
            int Travel => Math.Max(0, Length - 6 - ThumbLength);
            int ThumbLength => Math.Min(Math.Max(0, Length - 6),
                Math.Max(26, (int)((Length - 6) * (double)page / Math.Max(1, limit + page))));
            int ThumbStart => 3 + (int)Math.Round(Travel * (double)position / Math.Max(1, limit));

            public ScrollTrack(Control owner, bool vertical)
            {
                this.owner = owner;
                this.vertical = vertical;
                gridBar = owner.Controls.OfType<ScrollBar>().FirstOrDefault(b => vertical ? b is VScrollBar : b is HScrollBar);
                BackColor = Theme.Surface;
                TabStop = false;
                DoubleBuffered = true;
                SetStyle(ControlStyles.Selectable, false);
                SetStyle(ControlStyles.ResizeRedraw, true);
            }

            public bool Sync()
            {
                int newPosition, newPage, newLimit;
                if (owner is DataGridView grid)
                {
                    if (gridBar == null || !gridBar.Visible) return false;
                    if (vertical)
                    {
                        newPage = Math.Max(1, (grid.ClientSize.Height - grid.ColumnHeadersHeight -
                            (grid.Controls.OfType<HScrollBar>().Any(b=>b.Visible) ? SystemInformation.HorizontalScrollBarHeight : 0)) / grid.RowTemplate.Height);
                        newPosition = Math.Max(0, grid.FirstDisplayedScrollingRowIndex);
                        newLimit = grid.RowCount - newPage;
                    }
                    else
                    {
                        newPosition = grid.HorizontalScrollingOffset;
                        newPage = gridBar.LargeChange;
                        newLimit = gridBar.Maximum - newPage;
                    }
                }
                else
                {
                    int border = vertical ? owner.Width - owner.ClientSize.Width : owner.Height - owner.ClientSize.Height;
                    if (border < (vertical ? SystemInformation.VerticalScrollBarWidth : SystemInformation.HorizontalScrollBarHeight)) return false;
                    var info = new ScrollInfo { Size = Marshal.SizeOf(typeof(ScrollInfo)), Mask = 7 };
                    GetScrollInfo(owner.Handle, vertical ? 1 : 0, ref info);
                    newPosition = info.Position;
                    newPage = Math.Max(1, info.Page);
                    newLimit = info.Maximum - newPage + 1;
                }
                newLimit = Math.Max(0,newLimit);
                if (position != newPosition || limit != newLimit || page != newPage)
                {
                    position = newPosition;
                    limit = newLimit;
                    page = newPage;
                    Invalidate();
                }
                return true;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                if (limit == 0 || ThumbLength < 8) return;
                int size = dragging || hover ? 10 : 7;
                int x = vertical ? (Width-size)/2 : ThumbStart;
                int y = vertical ? ThumbStart : (Height-size)/2;
                int w = vertical ? size : ThumbLength;
                int h = vertical ? ThumbLength : size;
                var color = dragging ? Theme.ThumbActive : hover ? Theme.ThumbHover : Theme.Thumb;
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var shape = new GraphicsPath())
                using (var brush = new SolidBrush(color))
                {
                    shape.AddArc(x,y,size,size,180,90);
                    shape.AddArc(x+w-size,y,size,size,270,90);
                    shape.AddArc(x+w-size,y+h-size,size,size,0,90);
                    shape.AddArc(x,y+h-size,size,size,90,90);
                    shape.CloseFigure();
                    e.Graphics.FillPath(brush,shape);
                }
            }

            protected override void OnMouseEnter(EventArgs e) { hover=true; Invalidate(); }
            protected override void OnMouseLeave(EventArgs e) { hover=false; Invalidate(); }
            protected override void OnMouseDown(MouseEventArgs e)
            {
                if(e.Button!=MouseButtons.Left || !Sync() || limit==0) return;
                int offset=(vertical ? e.Y : e.X)-ThumbStart;
                if(offset<0 || offset>=ThumbLength)
                {
                    MoveTo(position+(offset<0 ? -page : page));
                    return;
                }
                grabOffset=offset;
                dragging=true;
                Capture=true;
                Invalidate();
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                if(!dragging || Travel==0) return;
                int pixel=Math.Max(0, Math.Min(Travel,(vertical ? e.Y : e.X)-3-grabOffset));
                MoveTo((int)Math.Round(pixel*(double)limit/Travel));
            }

            protected override void OnMouseCaptureChanged(EventArgs e)
            {
                dragging=false;
                Invalidate();
                base.OnMouseCaptureChanged(e);
            }

            protected override void OnMouseWheel(MouseEventArgs e)
            {
                if(vertical) SendMessage(owner.Handle,0x020A,new IntPtr(e.Delta<<16),IntPtr.Zero);
                else MoveTo(position-Math.Sign(e.Delta)*48);
                if(e is HandledMouseEventArgs handled) handled.Handled=true;
            }

            void MoveTo(int value)
            {
                value=Math.Max(0,Math.Min(limit,value));
                if(value==position || !owner.IsHandleCreated) return;
                if(owner is DataGridView grid)
                {
                    if(vertical && value<grid.RowCount) grid.FirstDisplayedScrollingRowIndex=value;
                    if(!vertical) grid.HorizontalScrollingOffset=value;
                }
                else if(vertical && owner is ListBox list)
                    list.TopIndex=value;
                else if(vertical)
                    SendMessage(owner.Handle,0x00B6,IntPtr.Zero,new IntPtr(value-position)); // EM_LINESCROLL
                else
                    SendMessage(owner.Handle,0x0114,new IntPtr((value<<16)|4),IntPtr.Zero); // WM_HSCROLL, SB_THUMBPOSITION
                Sync();
                Invalidate();
            }

            [StructLayout(LayoutKind.Sequential)]
            struct ScrollInfo
            {
                public int Size, Mask, Minimum, Maximum, Page, Position, TrackPosition;
            }

            [DllImport("user32.dll")]
            static extern bool GetScrollInfo(IntPtr window, int bar, ref ScrollInfo info);

            [DllImport("user32.dll")]
            static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
        }
    }
}
