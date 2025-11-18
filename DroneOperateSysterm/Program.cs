using Sandbox.Game.EntityComponents;
using Sandbox.ModAPI.Ingame;
using Sandbox.ModAPI.Interfaces;
using SpaceEngineers.Game.ModAPI.Ingame;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using VRage;
using VRage.Collections;
using VRage.Game;
using VRage.Game.Components;
using VRage.Game.GUI.TextPanel;
using VRage.Game.ModAPI.Ingame;
using VRage.Game.ModAPI.Ingame.Utilities;
using VRage.Game.ObjectBuilders.Definitions;
using VRageMath;

namespace IngameScript
{
    partial class Program : MyGridProgram
    {
        IMyTextSurface lcd;
        IMyTextSurface m_lcd_msgscreen;
        List<IMyShipController> ctrls;
        IMyShipToolBase toolActivator;
        Vector2 screenSize;
        Vector2 cursorPosition = new Vector2(150f, 150f);
        Vector2 Cumulative = new Vector2();
        // 控制捕获标志
        bool captureControls = false;
        int runTimes = 0;

        public static class Config
        {
            public static readonly float MouseSpeedMult = 1f;    // 鼠标移动速度乘数
            public static readonly bool MouseFlipY = false;      // 是否翻转Y轴


            public static Color NormalButtonColor = new Color(30, 30, 30);      // 正常按钮颜色
            public static Color HoverButtonColor = new Color(232, 132, 132);    // 悬停按钮颜色  
            public static Color ActiveButtonColor = new Color(80, 190, 100);    // 激活按钮颜色
            public static Color TextColor = Color.White;                             // 文本颜色
            public static Color CursorColor = Color.Yellow;                          // 光标颜色

            public static float ButtonWidth = 90f;                                   // 按钮宽度
            public static float ButtonHeight = 50f;                                  // 按钮高度
            public static float ButtonSpacing = 10f;                                 // 按钮间距
        }

        public Program()
        {
            Runtime.UpdateFrequency = UpdateFrequency.Update1;
            m_lcd_msgscreen = GridTerminalSystem.GetBlockWithName("MessageScreen") as IMyTextSurface;
            lcd = GridTerminalSystem.GetBlockWithName("Control LCD") as IMyTextSurface;

            //获取本操作系统相关组件
            var operatingSystemGroup = GetThisBlockGroup(Me);
            if (operatingSystemGroup == null)
            {
                Runtime.UpdateFrequency = UpdateFrequency.Once;
                Echo("没有找到包含本编程块的组，停止运行！");
            }
            else
            {
                ctrls = new List<IMyShipController>();
                GridTerminalSystem.GetBlocksOfType(ctrls);

                toolActivator = GridTerminalSystem.GetBlockWithName("MouseCheck") as IMyShipToolBase;

                UserCtrlListener = new InputListener(ctrls, toolActivator, () => runTimes);
            }

            if (lcd == null || m_lcd_msgscreen == null)
            {
                Echo($"缺少操作屏幕{lcd}或者信息屏幕{m_lcd_msgscreen}！！请检查并安装。");
            }
            else
            {
                lcd.ContentType = ContentType.TEXT_AND_IMAGE;
                lcd.WriteText("请坐入控制座椅以启用交互界面");
            }
        }

        public void Save()
        {

        }

        bool needsUpdate = true;
        int inputIdleTickCounter;
        //static string lastKey = "";
        bool keyDown = false;
        bool click = false;

        public void Main(string argument, UpdateType updateSource)
        {
            screenSize = lcd.SurfaceSize;

            if (ctrls.Count == 0 || lcd == null)
            {
                Echo("未找到控制座椅或LCD！");
                return;
            }

            ByteJump();

            var surfOffset = new RectangleF((lcd.TextureSize - lcd.SurfaceSize) / 2f, lcd.SurfaceSize);


            //bool sensePlayer = false;
            bool uiAction = false;

            UserCtrlListener.PrepairBeforTick();//调用预处理函数获取激活的座椅控制器
            if (UserCtrlListener.GetControlledCockpit() != null)
            {
                captureControls = true;
            }

            if (captureControls) // 当控制座椅捕获时
            {
                lcd.ContentType = ContentType.SCRIPT;

                // 获取旋转输入
                var r = UserCtrlListener.GetRot();
                if (r.LengthSquared() > 0)
                {
                    // 根据设置翻转Y轴
                    if (Config.MouseFlipY)
                        r.X *= -1;

                    // 计算光标位置偏移量
                    var adj = Cumulative + r * Config.MouseSpeedMult;
                    adj.X = Math.Min(Math.Abs(adj.X), screenSize.Y / 2f) * Math.Sign(adj.X);
                    adj.Y = Math.Min(Math.Abs(adj.Y), screenSize.X / 2f) * Math.Sign(adj.Y);
                    Cumulative = adj;
                    uiAction = true;
                }

                cursorPosition = surfOffset.Position + new Vector2(Cumulative.Y, Cumulative.X) + surfOffset.Size / 2;
            }

            if (needsUpdate)
            {
                backGround = new BackGroundGenerate(screenSize);
                backGround.CreateBG();
                statement = new StateGenerate(screenSize);
                statement.CreateState();
                flightRount = new FlightRountGenerate(screenSize);
                flightRount.CreateFlightRount();

                droneList = null;
                Orepoints = new List<OrePoint>();
                Buttons = new List<UIButton>();
                m_GuiH = new GuiHandler(lcd, UserCtrlListener.GetControlledCockpit(), backGround, statement, flightRount, droneList, Orepoints, Buttons);
                m_GuiH.Handle(keyDown, click, cursorPosition);

                lcd.ContentType = ContentType.SCRIPT;
                lcd.ScriptBackgroundColor = Color.Transparent;
                lcd.Script = "";
            }

            if (!uiAction && (inputIdleTickCounter++ > 60))
            {
                inputIdleTickCounter = 0;
                needsUpdate = false;
            }
            else
            {
                needsUpdate = true;
            }

            //调用按键
            if (captureControls)
            {
                if (UserCtrlListener.CheckKeyDown("e") || UserCtrlListener.CheckKeyDown("tool"))
                {
                    keyDown = true;
                }

                if (UserCtrlListener.KeyReleased("e") || UserCtrlListener.KeyReleased("tool"))
                {
                    //lastKey = "E";
                    keyDown = false;
                    click = true;

                    var btn = Buttons.FirstOrDefault(b => b.Contains(cursorPosition));

                    if (btn != null)
                    {
                        btn.HandleMouseClick(btn, click, cursorPosition, m_lcd_msgscreen);
                    }
                    var opt = Orepoints.FirstOrDefault(o => o.Contains(cursorPosition));
                    if (opt != null)
                    {
                        //调用事件处理函数
                        //opt.HandleMouseClick(click, cursorPosition);
                        ShowMessage(m_lcd_msgscreen, $"[{DateTime.Now}]\r\n - 选择了矿点: {opt.Text}");
                    }
                    click = false;
                    uiAction = true;
                }
                else if (UserCtrlListener.KeyReleased("q"))
                {
                    //lastKey = "Q";
                    //menuController.Escape();
                    uiAction = true;
                }
            }
        }

        private void ByteJump()
        {
            runTimes++;
            Echo($"程序运行次数：{runTimes.ToString()}");

            IMyTextSurface surface = Me.GetSurface(0);
            string[] jumpPattern = {
                "|---------\n程序正在运行",
                "-|--------\n程序正在运行",
                "--|-------\n程序正在运行",
                "---|------\n程序正在运行",
                "----|-----\n程序正在运行",
                "-----|----\n程序正在运行",
                "------|---\n程序正在运行",
                "-------|--\n程序正在运行",
                "--------|-\n程序正在运行",
                "---------|\n程序正在运行",
                "--------|-\n程序正在运行",
                "-------|--\n程序正在运行",
                "------|---\n程序正在运行",
                "-----|----\n程序正在运行",
                "----|-----\n程序正在运行",
                "---|------\n程序正在运行",
                "--|-------\n程序正在运行",
                "-|--------\n程序正在运行",
            };

            string displayText = jumpPattern[runTimes % jumpPattern.Length];
            surface.FontColor = Color.LightGreen;
            surface.FontSize = 2.4f;
            surface.Alignment = TextAlignment.CENTER;
            surface.TextPadding = 20f;
            surface.ContentType = ContentType.TEXT_AND_IMAGE;
            surface.WriteText(displayText);
            Echo(displayText);
        }

        //根据提供的方块获取方块所在的组
        private IMyBlockGroup GetThisBlockGroup(IMyTerminalBlock block)
        {
            List<IMyBlockGroup> groups = new List<IMyBlockGroup>();
            GridTerminalSystem.GetBlockGroups(groups);
            return groups.Where(g =>
            {
                var bs = new List<IMyTerminalBlock>();
                g.GetBlocksOfType(bs);
                return bs.Contains(block);

            }).FirstOrDefault();
        }

        GuiHandler m_GuiH;
        //交互界面渲染器
        public class GuiHandler
        {
            // === 核心组件 ===
            IMyTextSurface m_InfoSurface;
            IMyShipController m_controller;
            // === UI 状态缓存:上一帧的 UI 元素 ===
            List<MySprite> lastFrameSprites = new List<MySprite>();
            private bool m_orepointsInitialized = false;
            private bool m_buttonsInitialized = false;
            private bool m_backgroundInitialized = false;

            BackGroundGenerate m_bgg;
            StateGenerate m_stg;
            FlightRountGenerate m_flgrt;
            DroneList m_dlst;
            List<OrePoint> m_oreponits;
            List<UIButton> m_btns;

            public GuiHandler(
                IMyTextSurface InfoSurface,
                IMyShipController controller,
                BackGroundGenerate bgg,
                StateGenerate stg,
                FlightRountGenerate flgrt,
                DroneList dlst,
                List<OrePoint> orePonits,
                List<UIButton> btns)
            {
                m_InfoSurface = InfoSurface;
                m_controller = controller;
                m_bgg = bgg;
                m_stg = stg;
                m_flgrt = flgrt;
                m_dlst = dlst;
                m_oreponits = orePonits;
                m_btns = btns;
            }

            // 主处理方法 - 每帧调用（核心渲染和交互处理）
            public void Handle(bool keyDown, bool click, Vector2 cursorPosition)
            {
                Vector2 m_vpSize = m_InfoSurface.SurfaceSize;
                // 创建外光标精灵
                MySprite cursorOut = MySprite.CreateSprite("Triangle", cursorPosition, new Vector2(11, 17));
                cursorOut.Color = Color.White;
                cursorOut.RotationOrScale = -0.6f;
                // 创建内光标精灵
                MySprite cursorInner = MySprite.CreateSprite("Triangle", cursorPosition, new Vector2(10, 16));
                cursorInner.Color = Color.GreenYellow.Alpha(0.8f);
                cursorInner.RotationOrScale = -0.6f;

                //无人机列表
                Vector2 dlstTitltPos = new Vector2(m_vpSize.X * 0.3f, m_vpSize.Y * 0.04f);
                float dlstWidth = (m_vpSize.X * 0.6f - Config.ButtonSpacing * 7) / 6;
                float dlstHeight = m_vpSize.Y * 0.06f;
                Vector2 dlstSize = new Vector2(dlstWidth, dlstHeight);
                Vector2 dlsthdPos = new Vector2(Config.ButtonSpacing + dlstWidth / 2, m_vpSize.Y * (0.04f + 0.08f));
                Vector2 dlstDataPos = new Vector2(Config.ButtonSpacing + dlstWidth / 2, m_vpSize.Y * (0.04f + 0.16f));
                //在线无人机统计
                int dlstNum = 2;
                string[,] dlstData = new string[dlstNum, 6];
                for (int i = 0; i < dlstNum; i++)
                {
                    dlstData[i, 0] = "采矿中";
                    dlstData[i, 1] = "OnAir";
                    dlstData[i, 2] = "ToOrePosition";
                    dlstData[i, 3] = "26米";
                    dlstData[i, 4] = "自动";
                    dlstData[i, 5] = "545833648";
                }
                m_dlst = new DroneList(dlstTitltPos, dlsthdPos, dlstSize, dlstDataPos, dlstData, dlstNum);
                m_dlst.DrawDroneList();

                //创建所有矿点精灵
                //创建标题
                MySprite OrePointsTitle = AddText("矿点分布图", new Vector2(m_vpSize.X * 0.8f, m_vpSize.Y * 0.04f), Color.White, TextAlignment.CENTER, 0.8f);
                //创建矿点
                if (!m_orepointsInitialized)
                {
                    int num = 0;
                    for (int i = 0; i < 3; i++)
                    {
                        float yPos = m_vpSize.Y * 0.2f + i * m_vpSize.Y * 0.1f;
                        for (int j = 0; j < 3; j++)
                        {
                            float xPos = m_vpSize.X * 0.7f + j * m_vpSize.X * 0.1f;
                            num++;
                            string Id = $"Id:{num.ToString()}";
                            string Text = $"采矿点：{num.ToString()}";
                            string Command = $"Cmd:{num.ToString()}";
                            string promtText = $"单击取消/选中矿点:{num.ToString()}";

                            Vector2 orePointPos = new Vector2(xPos, yPos);
                            Vector2 size = new Vector2(m_vpSize.X * 0.02f, m_vpSize.Y * 0.04f);//修改
                            OrePoint OrePoints = new OrePoint(Id, Text, Command, promtText, orePointPos, 30);
                            m_oreponits.Add(OrePoints);
                        }
                    }
                    m_orepointsInitialized = true;
                }

                // 创建所有按钮精灵 
                if (!m_buttonsInitialized) //只创建一次，避免重复创建按钮
                {
                    m_btns.Add(new UIButton("btn_RecallCurrent", "召回当前", "command:RecallCurrent", "单击召回当前选中无人机。",
                        new Vector2(m_vpSize.X * 0.6f + Config.ButtonSpacing, m_vpSize.Y - Config.ButtonSpacing - Config.ButtonHeight),
                        new Vector2(Config.ButtonWidth, Config.ButtonHeight)));

                    m_btns.Add(new UIButton("btn_RecallAll", "召回全部", "command:RecallAll", "单击召回所有无人机。",
                        new Vector2(m_vpSize.X * 0.6f + Config.ButtonSpacing * 2 + Config.ButtonWidth * 1f, m_vpSize.Y - Config.ButtonSpacing - Config.ButtonHeight),
                        new Vector2(Config.ButtonWidth, Config.ButtonHeight)));

                    m_btns.Add(new UIButton("btn_Repair", "自动维修", "command:Repair", "单击打开当前无人机投影，返回基地时开始自动维修。",
                        new Vector2(m_vpSize.X * 0.6f + Config.ButtonSpacing * 3 + Config.ButtonWidth * 2f, m_vpSize.Y - Config.ButtonSpacing - Config.ButtonHeight),
                        new Vector2(Config.ButtonWidth, Config.ButtonHeight)));

                    m_btns.Add(new UIButton("btn_Refresh", "更新状态", "command:Refresh", "刷新无人机信息状态，并回馈给控制台面板。",
                        new Vector2(m_vpSize.X * 0.6f + Config.ButtonSpacing * 4 + Config.ButtonWidth * 3f, m_vpSize.Y - Config.ButtonSpacing - Config.ButtonHeight),
                        new Vector2(Config.ButtonWidth, Config.ButtonHeight)));

                    m_buttonsInitialized = true;
                }

                lastFrameSprites.Clear();//清除上一帧的内容

                //添加当前帧内容
                if (!m_backgroundInitialized)
                {
                    lastFrameSprites.AddRange(m_bgg.GetBackground()); // 背景精灵
                    m_backgroundInitialized = true;
                }


                lastFrameSprites.AddRange(m_stg.GetStates()); // 状态精灵
                lastFrameSprites.AddRange(m_flgrt.GetFlightRount()); // 飞行路径精灵             
                lastFrameSprites.AddRange(m_dlst.GetDroneList()); // 无人机列表精灵
                lastFrameSprites.Add(OrePointsTitle);//矿点标题

                //添加矿点功能提示文本
                string optPromtText = m_oreponits.FirstOrDefault(o => o.Contains(cursorPosition))?.PromtText;
                if (optPromtText != null)
                {
                    MySprite optPromtTextMst = AddText(optPromtText, new Vector2(m_vpSize.X * 0.8f, m_vpSize.Y * 0.4f + 25), Color.White, TextAlignment.CENTER, 0.6f);
                    lastFrameSprites.Add(optPromtTextMst);
                }

                //矿点悬停视觉反馈
                foreach (OrePoint orePoint in m_oreponits)
                {
                    orePoint.UpdateButtonHoverState(cursorPosition);
                }

                //矿点点击视觉反馈
                foreach (OrePoint opt in m_oreponits)
                {
                    opt.ShowMouseClick(keyDown, cursorPosition);
                }
                //绘制所有矿点
                foreach (var orepoint in m_oreponits)
                {
                    lastFrameSprites.Add(orepoint.DrawOrePoint());
                }

                //添加按钮功能提示文本
                string btnPromtText = m_btns.FirstOrDefault(b => b.Contains(cursorPosition))?.PromtText;
                if (btnPromtText != null)
                {
                    MySprite btnPromtTextMst = AddText(btnPromtText, new Vector2(m_vpSize.X * 0.6f + Config.ButtonSpacing, m_vpSize.Y - Config.ButtonSpacing - Config.ButtonHeight * 1.5f), Color.White, TextAlignment.LEFT, 0.6f);
                    lastFrameSprites.Add(btnPromtTextMst);
                }

                //渲染按钮悬停视觉反馈
                foreach (UIButton btn in m_btns)
                {
                    btn.UpdateButtonHoverState(cursorPosition);
                }
                //渲染按钮点击视觉反馈
                foreach (UIButton btn in m_btns)
                {
                    btn.ShowMouseClick(keyDown, cursorPosition);
                }

                //添加所有按钮到当前帧
                foreach (var btn in m_btns)
                {
                    List<MySprite> sprites = btn.DrawButton(btn);
                    foreach (MySprite sprite in sprites)
                    {
                        lastFrameSprites.Add(sprite);
                    }
                }


                lastFrameSprites.Add(cursorOut); // 添加外光标到当前帧
                lastFrameSprites.Add(cursorInner); // 添加内光标到当前帧



                // 绘制帧
                using (var frame = m_InfoSurface.DrawFrame())
                {
                    frame.AddRange(lastFrameSprites); // 将所有精灵添加到绘制帧
                }
                // 以下两行设置表面类型，可能是为了触发重绘（先设置为TEXT_AND_IMAGE，再设置为SCRIPT）
                m_InfoSurface.ContentType = ContentType.TEXT_AND_IMAGE;
                m_InfoSurface.ContentType = ContentType.SCRIPT;
            }
        }

        BackGroundGenerate backGround;
        //背景图示生成器
        public class BackGroundGenerate
        {
            List<MySprite> m_backGround = new List<MySprite>();
            // 当前视口尺寸（用于坐标转换）
            Vector2 m_vpSize;
            private const float thickness = 2f; // 线宽

            public BackGroundGenerate(Vector2 vpSize)
            {
                m_vpSize = vpSize;// 当前渲染目标尺寸（如LCD屏幕大小）
            }

            public void CreateBG()
            {
                // 绘制背景颜色
                MySprite bgColorb = AddPanel(
                    "SquareSimple",
                    m_vpSize / 2,
                    m_vpSize,
                    new Color(10, 20, 30),
                    TextAlignment.CENTER,
                    0.0f
                );
                m_backGround.Add(bgColorb);

                //=========绘制表格框架---START==================
                // 绘制竖线 (从顶部到底部)
                for (int i = 0; i < 12; i++)
                {
                    float xPos = i * m_vpSize.X / 10;
                    var vertLine = new MySprite()
                    {
                        Type = SpriteType.TEXTURE,
                        Data = "SquareSimple",
                        Position = new Vector2(xPos, m_vpSize.Y / 2),
                        Size = new Vector2(thickness, m_vpSize.Y),
                        RotationOrScale = 0f,
                        Color = Color.White,
                        Alignment = TextAlignment.CENTER,
                        FontId = "White"
                    };
                    if (i == 0 || i == 6 || i == 11)
                    {
                        m_backGround.Add(vertLine);
                    }
                }
                //绘制左下表格短竖线1
                MySprite vertLine_Short1 = AddPanel(
                "SquareSimple",
                new Vector2(m_vpSize.X * 0.3f, m_vpSize.Y * 0.8f),
                new Vector2(thickness, m_vpSize.Y * 0.4f),
                Color.White,
                TextAlignment.CENTER,
                0.0f
                );
                m_backGround.Add(vertLine_Short1);
                //绘制左下表格短竖线2
                MySprite vertLine_Short2 = AddPanel(
                    "SquareSimple",
                    new Vector2(m_vpSize.X * 0.05f, m_vpSize.Y * 0.8f),
                    new Vector2(thickness, m_vpSize.Y * 0.4f),
                    Color.White,
                    TextAlignment.CENTER,
                    0.0f
                );
                m_backGround.Add(vertLine_Short2);

                // 绘制水平线 (从上到下)
                MySprite horizontalLine1 = AddPanel(
                    "SquareSimple",
                    new Vector2(m_vpSize.X / 2, 1),
                    new Vector2(m_vpSize.X, 3),
                    Color.White,
                    TextAlignment.CENTER,
                    0.0f
                );
                m_backGround.Add(horizontalLine1);
                MySprite horizontalLine2 = AddPanel(
                "SquareSimple",
                new Vector2(m_vpSize.X / 2, m_vpSize.Y - 1),
                new Vector2(m_vpSize.X, 3),
                Color.White,
                TextAlignment.CENTER,
                0.0f
            );
                m_backGround.Add(horizontalLine2);
                MySprite horizontalLine3 = AddPanel(
                    "SquareSimple",
                    new Vector2(m_vpSize.X * 0.3f, m_vpSize.Y * 0.6f),
                    new Vector2(m_vpSize.X * 0.6f, 2),
                    Color.White,
                    TextAlignment.CENTER,
                    0.0f
                );
                m_backGround.Add(horizontalLine3);

                //绘制5条平行等距横线
                for (int i = 1; i < 6; i++)
                {
                    float yPos = m_vpSize.Y * 0.6f + (i * m_vpSize.Y * 0.4f) / 6;
                    MySprite horizontalLineShort = AddPanel(
                        "SquareSimple",
                        new Vector2(m_vpSize.X * 0.15f, yPos),
                        new Vector2(m_vpSize.X * 0.3f, 2),
                        Color.White,
                        TextAlignment.CENTER,
                        0.0f
                    );
                    m_backGround.Add(horizontalLineShort);
                }
                //=========绘制表格框架---END==============

                //绘制进度条背景
                for (int i = 0; i < 4; i++)
                {
                    float yPos = m_vpSize.Y * 0.6f + (i * m_vpSize.Y * 0.4f) / 6 + m_vpSize.Y * 0.033f;
                    MySprite bgBar = AddPanel(
                        "SquareSimple",
                        new Vector2(m_vpSize.X * 0.175f, yPos),
                        new Vector2(m_vpSize.X * 0.24f, m_vpSize.Y * 0.045f),
                        new Color(30, 30, 30),
                        TextAlignment.CENTER,
                        0.0f
                    );
                    m_backGround.Add(bgBar);
                }
            }

            public List<MySprite> GetBackground()
            {
                return m_backGround;
            }
        }

        DroneList droneList;
        //无人机列表图示生成器
        public class DroneList
        {
            List<MySprite> m_DroneList = new List<MySprite>();

            private const string title = "无人机列表";
            private Vector2 titlePosition;
            Vector2 headerSize;
            private static readonly string[] header = new string[6] { "任务", "位置", "飞行", "深度", "模式", "查看" };
            private Vector2 headerPosition;
            private string[,] data;
            private Vector2 dataPisition;
            private int onlineCount;
            public DroneList(
                Vector2 titlePosition,
                Vector2 headerPosition,
                Vector2 headerSize,
                Vector2 dataPosition,
                string[,] data,
                int onlineCount
            )
            {
                this.titlePosition = titlePosition;
                this.headerPosition = headerPosition;
                this.headerSize = headerSize;
                this.dataPisition = dataPosition;
                this.data = data;
                this.onlineCount = onlineCount;
            }

            public void DrawDroneList()
            {
                MySprite Title = AddText(
                    title,
                    titlePosition,
                    Color.White,
                    TextAlignment.CENTER,
                    0.8f
                );
                m_DroneList.Add(Title);

                //绘制表头外框
                for (int i = 0; i < 6; i++)
                {
                    MySprite HeaderOut = AddPanel(
                        "SquareSimple",
                        new Vector2(headerPosition.X + headerSize.X * i + Config.ButtonSpacing * i, headerPosition.Y),
                        headerSize,
                        Color.YellowGreen.Alpha(0.8f),
                        TextAlignment.CENTER,
                        0f
                    );
                    m_DroneList.Add(HeaderOut);
                }
                //绘制表头文本
                for (int i = 0; i < 6; i++)
                {
                    MySprite HeaderText = AddText(
                        header[i],
                        new Vector2(headerPosition.X + headerSize.X * i + Config.ButtonSpacing * i, headerPosition.Y - 8),
                        Color.White,
                        TextAlignment.CENTER,
                        0.6f
                    );
                    m_DroneList.Add(HeaderText);
                }
                //绘制数据列表
                for (int i = 0; i < onlineCount; i++)
                {
                    for (int j = 0; j < 6; j++)
                    {
                        MySprite HeaderData = AddText(
                            data[i, j],
                            new Vector2(dataPisition.X + headerSize.X * j + Config.ButtonSpacing * j, dataPisition.Y - 8 + headerSize.Y * i),
                            Color.White,
                            TextAlignment.CENTER,
                            0.6f
                        );
                        m_DroneList.Add(HeaderData);
                    }
                }
            }

            public List<MySprite> GetDroneList()
            {
                return m_DroneList;
            }
        }

        StateGenerate statement;
        //状态图示生成器
        public class StateGenerate
        {
            List<MySprite> m_States = new List<MySprite>();
            Vector2 m_vpSize;

            public StateGenerate(Vector2 vpSize)
            {
                m_vpSize = vpSize;
            }

            public void CreateState()
            {
                //绘制电量图标、进度条和文字
                float PowerPctg = 0.25f;
                Vector2 PowerIconPos = new Vector2(m_vpSize.X * 0.025f, m_vpSize.Y * 0.63f);
                Vector2 PowerIconSize = new Vector2(m_vpSize.X * 0.025f, m_vpSize.Y * 0.05f);
                string PowerIconData = "IconEnergy";
                MySprite PowerIcon = AddPanel(PowerIconData, PowerIconPos, PowerIconSize, ColorControl(PowerPctg), TextAlignment.CENTER, 0.0f);
                m_States.Add(PowerIcon);
                Vector2 PowerBarPos = new Vector2(m_vpSize.X * 0.055f, m_vpSize.Y * 0.633f);
                Vector2 PowerBarSize = new Vector2(m_vpSize.X * 0.24f * PowerPctg, m_vpSize.Y * 0.045f);
                MySprite PowerBar = AddPanel("SquareSimple", PowerBarPos, PowerBarSize, ColorControl(PowerPctg), TextAlignment.LEFT, 0.0f);
                m_States.Add(PowerBar);
                float PowerPctgNum = PowerPctg * 100;
                string PercentageTxt = $"电量：{PowerPctgNum:F2}%";
                Vector2 PowerPctgTxtPos = new Vector2(m_vpSize.X * 0.175f, m_vpSize.Y * 0.615f);
                MySprite PowerTxt = AddText(PercentageTxt, PowerPctgTxtPos, Color.White, TextAlignment.CENTER, 0.7f);
                m_States.Add(PowerTxt);

                //绘制氢气储量图标、进度条和文字
                float HydrogenPctg = 0.873f;
                Vector2 HydrogenIconPos = new Vector2(m_vpSize.X * 0.025f, m_vpSize.Y * 0.63f + (m_vpSize.Y * 0.4f) / 6);
                Vector2 HydrogenIconSize = new Vector2(m_vpSize.X * 0.025f, m_vpSize.Y * 0.05f);
                string HydrogenIconData = "IconHydrogen";
                MySprite HydrogenIcon = AddPanel(HydrogenIconData, HydrogenIconPos, HydrogenIconSize, ColorControl(HydrogenPctg), TextAlignment.CENTER, 0.0f);
                m_States.Add(HydrogenIcon);
                Vector2 HydrogenBarPos = new Vector2(m_vpSize.X * 0.055f, m_vpSize.Y * 0.633f + (m_vpSize.Y * 0.4f) / 6);
                Vector2 HydrogenBarSize = new Vector2(m_vpSize.X * 0.24f * HydrogenPctg, m_vpSize.Y * 0.045f);
                MySprite HydrogenBar = AddPanel("SquareSimple", HydrogenBarPos, HydrogenBarSize, ColorControl(HydrogenPctg), TextAlignment.LEFT, 0.0f);
                m_States.Add(HydrogenBar);
                float HydrogenPctgNum = HydrogenPctg * 100;
                string HydrogenPctgTxt = $"氢气：{HydrogenPctgNum:F2}%";
                Vector2 HydrogenTxtPos = new Vector2(m_vpSize.X * 0.175f, m_vpSize.Y * 0.615f + (m_vpSize.Y * 0.4f) / 6);
                MySprite HydrogenTxt = AddText(HydrogenPctgTxt, HydrogenTxtPos, Color.White, TextAlignment.CENTER, 0.7f);
                m_States.Add(HydrogenTxt);

                //绘制货箱储量图标、进度条和文字
                float ContainerPctg = 0.12f;
                Vector2 ContainerIconPos = new Vector2(m_vpSize.X * 0.025f, m_vpSize.Y * 0.635f + (2 * m_vpSize.Y * 0.4f) / 6);
                Vector2 ContainerIconSize = new Vector2(m_vpSize.X * 0.025f, m_vpSize.Y * 0.05f);
                string ContainerIconData = "Textures\\FactionLogo\\Builders\\BuilderIcon_1.dds";
                MySprite ContainerIcon = AddPanel(ContainerIconData, ContainerIconPos, ContainerIconSize, ColorControl(ContainerPctg), TextAlignment.CENTER, 0.0f);
                m_States.Add(ContainerIcon);
                Vector2 ContainerBarPos = new Vector2(m_vpSize.X * 0.055f, m_vpSize.Y * 0.633f + (2 * m_vpSize.Y * 0.4f) / 6);
                Vector2 ContainerBarSize = new Vector2(m_vpSize.X * 0.24f * ContainerPctg, m_vpSize.Y * 0.045f);
                MySprite ContainerBar = AddPanel("SquareSimple", ContainerBarPos, ContainerBarSize, ColorControl(ContainerPctg), TextAlignment.LEFT, 0.0f);
                m_States.Add(ContainerBar);
                float ContainerPctgNum = ContainerPctg * 100;
                string ContainerPctgTxt = $"货箱：{ContainerPctgNum:F2}%";
                Vector2 ContainerTxtPos = new Vector2(m_vpSize.X * 0.175f, m_vpSize.Y * 0.615f + (2 * m_vpSize.Y * 0.4f) / 6);
                MySprite ContainerTxt = AddText(ContainerPctgTxt, ContainerTxtPos, Color.White, TextAlignment.CENTER, 0.7f);
                m_States.Add(ContainerTxt);

                //绘制货物重量/最大推力的比值
                float HeavyPctg = 0.5f;
                Vector2 HeavyIconPos = new Vector2(m_vpSize.X * 0.025f, m_vpSize.Y * 0.63f + (3 * m_vpSize.Y * 0.4f) / 6);
                Vector2 HeavyIconSize = new Vector2(m_vpSize.X * 0.025f, m_vpSize.Y * 0.05f);
                string HeavyIconData = "Textures\\FactionLogo\\Others\\OtherIcon_2.dds";
                MySprite HeavyIcon = AddPanel(HeavyIconData, HeavyIconPos, HeavyIconSize, ColorControl(HeavyPctg), TextAlignment.CENTER, 0.0f);
                m_States.Add(HeavyIcon);
                Vector2 HeavyBarPos = new Vector2(m_vpSize.X * 0.055f, m_vpSize.Y * 0.633f + (3 * m_vpSize.Y * 0.4f) / 6);
                Vector2 HeavyBarSize = new Vector2(m_vpSize.X * 0.24f * HeavyPctg, m_vpSize.Y * 0.045f);
                MySprite HeavyBar = AddPanel("SquareSimple", HeavyBarPos, HeavyBarSize, ColorControl(HeavyPctg), TextAlignment.LEFT, 0.0f);
                m_States.Add(HeavyBar);
                float HeavyPctgNum = HeavyPctg * 100;
                string HeavyPctgTxt = $"重量：{HeavyPctgNum:F2}%";
                Vector2 HeavyTxtPos = new Vector2(m_vpSize.X * 0.175f, m_vpSize.Y * 0.615f + (3 * m_vpSize.Y * 0.4f) / 6);
                MySprite HeavyTxt = AddText(HeavyPctgTxt, HeavyTxtPos, Color.White, TextAlignment.CENTER, 0.7f);
                m_States.Add(HeavyTxt);

                //绘制无人机速度面板：
                float DroneSpeed = 16.54f;
                Vector2 DroneSpeedIconPos = new Vector2(m_vpSize.X * 0.025f, m_vpSize.Y * 0.634f + (4 * m_vpSize.Y * 0.4f) / 6);
                Vector2 DroneSpeedIconSize = new Vector2(m_vpSize.X * 0.025f, m_vpSize.Y * 0.05f);
                string DroneSpeedIconData = "Textures\\FactionLogo\\Others\\OtherIcon_18.dds";
                MySprite DronespeedIcon = AddPanel(DroneSpeedIconData, DroneSpeedIconPos, DroneSpeedIconSize, ColorControl(DroneSpeed / 100), TextAlignment.CENTER, 0.0f);
                m_States.Add(DronespeedIcon);
                float DronespeedNum = DroneSpeed;
                string DronespeedNumTxt = $"无人机速度：{DronespeedNum:F2}米/秒";
                Vector2 DronespeedTxtPos = new Vector2(m_vpSize.X * 0.06f, m_vpSize.Y * 0.615f + (4 * m_vpSize.Y * 0.4f) / 6);
                MySprite DronespeedTxt = AddText(DronespeedNumTxt, DronespeedTxtPos, Color.White, TextAlignment.LEFT, 0.7f);
                m_States.Add(DronespeedTxt);

                //绘制无人机平衡夹角
                float DroneHorizontalAngle = 36.54f;
                Vector2 HorizontalAngleIconPos = new Vector2(m_vpSize.X * 0.025f, m_vpSize.Y * 0.63f + (5 * m_vpSize.Y * 0.4f) / 6);
                Vector2 HorizontalAngleIconSize = new Vector2(m_vpSize.X * 0.025f, m_vpSize.Y * 0.05f);
                string HorizontalAngleIconData = "Textures\\FactionLogo\\Others\\OtherIcon_20.dds";
                MySprite HorizontalAngleIcon = AddPanel(HorizontalAngleIconData, HorizontalAngleIconPos, HorizontalAngleIconSize, ColorControl(DroneHorizontalAngle / 100), TextAlignment.CENTER, 0.0f);
                m_States.Add(HorizontalAngleIcon);
                float HorizontalAngleNum = DroneHorizontalAngle;
                string HorizontalAngleNumTxt = $"无人机倾斜：{DroneHorizontalAngle:F2}°";
                Vector2 HorizontalAngleTxtPos = new Vector2(m_vpSize.X * 0.06f, m_vpSize.Y * 0.61f + (5 * m_vpSize.Y * 0.4f) / 6);
                MySprite HorizontalAngleTxt = AddText(HorizontalAngleNumTxt, HorizontalAngleTxtPos, Color.White, TextAlignment.LEFT, 0.7f);
                m_States.Add(HorizontalAngleTxt);
            }

            public Color ColorControl(float percentage)
            {
                Color m_PromptColor;
                if (percentage >= 0.6)
                {
                    m_PromptColor = Color.Green;
                }
                else if (percentage >= 0.2 && percentage < 0.8)
                {
                    m_PromptColor = Color.Orange;
                }
                else
                {
                    m_PromptColor = Color.Red;
                }
                return m_PromptColor;
            }

            public List<MySprite> GetStates()
            {
                return m_States;
            }
        }

        FlightRountGenerate flightRount;
        //飞行路径图示生成器
        public class FlightRountGenerate
        {
            List<MySprite> m_FlightRount = new List<MySprite>();
            Vector2 m_vpSize;

            public FlightRountGenerate(Vector2 vpSize)
            {
                m_vpSize = vpSize;
            }

            public void CreateFlightRount()
            {
                //添加地平线
                MySprite horizon = AddPanel(
                    "SquareSimple",
                    new Vector2(m_vpSize.X * 0.31f, m_vpSize.Y * 0.92f),
                    new Vector2(m_vpSize.X * 0.28f, 2),
                    Color.Yellow,
                    TextAlignment.LEFT,
                    0.0f
                );
                m_FlightRount.Add(horizon);

                //添加位置信息
                Vector3D currentPos = new Vector3D(255, 364, 981);
                MySprite locationTxt = AddText(
                    $"位置：{currentPos:F2}",
                    new Vector2(m_vpSize.X * 0.31f, m_vpSize.Y * 0.615f),
                    Color.White,
                    TextAlignment.LEFT,
                    0.5f
                );
                m_FlightRount.Add(locationTxt);

                //添加分段飞行指示图
                //基站横线
                MySprite stationLine = AddPanel(
                    "SquareSimple",
                    new Vector2(m_vpSize.X * 0.375f, m_vpSize.Y * 0.70f),
                    new Vector2(m_vpSize.X * 0.08f, 2),
                    Color.White,
                    TextAlignment.CENTER,
                    0.0f
                );
                m_FlightRount.Add(stationLine);
                //基站方块
                MySprite stationSquare = AddPanel(
                    "SquareSimple",
                    new Vector2(m_vpSize.X * 0.375f, m_vpSize.Y * 0.7f),
                    new Vector2(m_vpSize.X * 0.03f, m_vpSize.Y * 0.06f),
                    Color.White,
                    TextAlignment.CENTER,
                    0.0f
                );
                m_FlightRount.Add(stationSquare);
                //预停靠位置示意图
                MySprite preDockingLcn = AddPanel(
                    "SquareSimple",
                    new Vector2(m_vpSize.X * 0.375f, m_vpSize.Y * 0.815f),
                    new Vector2(m_vpSize.X * 0.012f, m_vpSize.Y * 0.16f),
                    Color.White,
                    TextAlignment.CENTER,
                    0.0f
                );
                m_FlightRount.Add(preDockingLcn);
                MySprite preDockingLcnOut = AddPanel(
                    "SquareSimple",
                    new Vector2(m_vpSize.X * 0.375f, m_vpSize.Y * 0.815f),
                    new Vector2(m_vpSize.X * 0.012f - 2, m_vpSize.Y * 0.16f - 2),
                    new Color(10, 20, 30),
                    TextAlignment.CENTER,
                    0.0f
                );
                m_FlightRount.Add(preDockingLcnOut);

                //ToPortEntrance-BackToPreDockingPosition
                MySprite tpe_btp = AddPanel(
                    "SquareSimple",
                    new Vector2(m_vpSize.X * 0.4125f, m_vpSize.Y * 0.88f),
                    new Vector2(m_vpSize.X * 0.059f, m_vpSize.Y * 0.024f),
                    Color.White,
                    TextAlignment.CENTER,
                    0.0f
                );
                m_FlightRount.Add(tpe_btp);
                MySprite tpe_btpOut = AddPanel(
                    "SquareSimple",
                    new Vector2(m_vpSize.X * 0.4125f, m_vpSize.Y * 0.88f),
                    new Vector2(m_vpSize.X * 0.059f - 2, m_vpSize.Y * 0.024f - 2),
                    new Color(10, 20, 30),
                    TextAlignment.CENTER,
                    0.0f
                );
                m_FlightRount.Add(tpe_btpOut);

                //AutoToHoverPosition-PreciseeBackToPorEntrance
                MySprite ath_pbpe = AddPanel(
                    "SquareSimple",
                    new Vector2(m_vpSize.X * 0.45f, m_vpSize.Y * 0.78f),
                    new Vector2(m_vpSize.X * 0.012f, m_vpSize.Y * 0.23f),
                    Color.White,
                    TextAlignment.CENTER,
                    0.0f
                );
                m_FlightRount.Add(ath_pbpe);
                MySprite ath_pbpeOut = AddPanel(
                    "SquareSimple",
                    new Vector2(m_vpSize.X * 0.45f, m_vpSize.Y * 0.78f),
                    new Vector2(m_vpSize.X * 0.012f - 2, m_vpSize.Y * 0.23f - 2),
                    Color.Green,
                    TextAlignment.CENTER,
                    0.0f
                );
                m_FlightRount.Add(ath_pbpeOut);

                //PreciseToHoverposition-AutoPilotBackToPortEntrance
                MySprite pth_apbte = AddPanel(
                    "SquareSimple",
                    new Vector2(m_vpSize.X * 0.4875f, m_vpSize.Y * 0.677f),
                    new Vector2(m_vpSize.X * 0.059f, m_vpSize.Y * 0.024f),
                    Color.White,
                    TextAlignment.CENTER,
                    0.0f
                );
                m_FlightRount.Add(pth_apbte);
                MySprite pth_apbteOut = AddPanel(
                    "SquareSimple",
                    new Vector2(m_vpSize.X * 0.4875f, m_vpSize.Y * 0.677f),
                    new Vector2(m_vpSize.X * 0.059f - 2, m_vpSize.Y * 0.024f - 2),
                    new Color(10, 20, 30),
                    TextAlignment.CENTER,
                    0.0f
                );
                m_FlightRount.Add(pth_apbteOut);

                //ToOrePosition-BackToHoverposition
                MySprite top_bth = AddPanel(
                    "SquareSimple",
                    new Vector2(m_vpSize.X * 0.525f, m_vpSize.Y * 0.81f),
                    new Vector2(m_vpSize.X * 0.012f, m_vpSize.Y * 0.29f),
                    Color.White,
                    TextAlignment.CENTER,
                    0.0f
                );
                m_FlightRount.Add(top_bth);
                MySprite top_bthOut = AddPanel(
                    "SquareSimple",
                    new Vector2(m_vpSize.X * 0.525f, m_vpSize.Y * 0.81f),
                    new Vector2(m_vpSize.X * 0.012f - 2, m_vpSize.Y * 0.29f - 2),
                    new Color(10, 20, 30),
                    TextAlignment.CENTER,
                    0.0f
                );
                m_FlightRount.Add(top_bthOut);
                //=================绘制飞行示意图---END=================
            }

            public List<MySprite> GetFlightRount()
            {
                return m_FlightRount;
            }
        }

        List<OrePoint> Orepoints;
        //矿点（单个）
        public class OrePoint
        {
            public List<MySprite> m_OrePionts = new List<MySprite>();
            public MySprite m_OrePiont = new MySprite();

            public string Id;              // 按钮标识
            public string Text;            // 显示文本
            public string Command;         // 执行命令
            public string PromtText;       // 提示文本
            public CircleF Circle;         // 按钮区域
            public Color NormalColor;      // 正常颜色
            public Color HoverColor;       // 悬停颜色
            public Color ActiveColor;      // 激活颜色
            public bool IsHovered;         // 悬停状态
            public bool IsActive;          // 激活状态

            public OrePoint(string id, string text, string command, string promtText, Vector2 position, float radius)
            {

                Id = id;
                Text = text;
                Command = command;
                PromtText = promtText;
                Circle = new CircleF(position, radius);
                NormalColor = Color.White;
                HoverColor = Config.HoverButtonColor;
                ActiveColor = Config.ActiveButtonColor;
                IsHovered = false;
                IsActive = false;
            }

            //生成单个矿点精灵
            public MySprite DrawOrePoint()
            {
                m_OrePiont = AddPanel("Circle", Circle.Center, new Vector2(Circle.Radius, Circle.Radius), GetCurrentColor(), TextAlignment.CENTER, 0.0f);
                return m_OrePiont;
            }

            public bool Contains(Vector2 cursorPosition)
            {
                return Circle.Contains(cursorPosition);
            }

            public Color GetCurrentColor()
            {
                if (IsActive) return ActiveColor;
                if (IsHovered) return HoverColor;
                return NormalColor;
            }

            public void UpdateButtonHoverState(Vector2 cursorPosition)
            {
                IsHovered = Contains(cursorPosition);
            }
            public void ShowMouseClick(bool keyDown, Vector2 cursorPosition)
            {
                if (keyDown && Contains(cursorPosition))
                {
                    IsActive = !IsActive;
                }
            }

            public void HandleMouseClick()
            {

            }

        }

        public class MiningTask
        {
            public Queue<OrePoint> ToBeMinedPosition = new Queue<OrePoint>();

        }

        //按钮图示生成器
        List<UIButton> Buttons;
        public class UIButton
        {
            List<MySprite> m_Buttons = new List<MySprite>();

            public string Id;              // 按钮标识
            public string Text;            // 显示文本
            public string Command;         // 执行命令
            public string PromtText;       // 提示文本
            public RectangleF Bounds;      // 按钮区域
            public Color NormalColor;      // 正常颜色
            public Color HoverColor;       // 悬停颜色
            public Color ActiveColor;      // 激活颜色
            public bool IsHovered;         // 悬停状态
            public bool IsActive;          // 激活状态

            public UIButton(string id, string text, string command, string promtText, Vector2 position, Vector2 size)
            {
                Id = id;
                Text = text;
                Command = command;
                PromtText = promtText;
                Bounds = new RectangleF(position.X, position.Y, size.X, size.Y);
                NormalColor = Config.NormalButtonColor;
                HoverColor = Config.HoverButtonColor;
                ActiveColor = Config.ActiveButtonColor;
                IsHovered = false;
                IsActive = false;
            }

            // 绘制按钮
            public List<MySprite> DrawButton(UIButton button)
            {
                // 按钮边框
                var buttonBorder = new MySprite()
                {
                    Type = SpriteType.TEXTURE,
                    Data = "SquareSimple",
                    Position = new Vector2(button.Bounds.Center.X, button.Bounds.Center.Y),
                    Size = new Vector2(button.Bounds.Width + 4, button.Bounds.Height + 4),
                    Color = Color.White,
                    Alignment = TextAlignment.CENTER
                };
                m_Buttons.Add(buttonBorder);

                // 按钮背景
                var buttonBackground = new MySprite()
                {
                    Type = SpriteType.TEXTURE,
                    Data = "SquareSimple",
                    Position = new Vector2(button.Bounds.Center.X, button.Bounds.Center.Y),
                    Size = new Vector2(button.Bounds.Width, button.Bounds.Height),
                    Color = button.GetCurrentColor(),
                    Alignment = TextAlignment.CENTER
                };
                m_Buttons.Add(buttonBackground);

                // 按钮文本
                var buttonText = new MySprite()
                {
                    Type = SpriteType.TEXT,
                    Data = button.Text,
                    Position = new Vector2(button.Bounds.Center.X, button.Bounds.Center.Y - 10f),
                    Color = Config.TextColor,
                    FontId = "White",
                    Alignment = TextAlignment.CENTER,
                    RotationOrScale = 0.7f
                };
                m_Buttons.Add(buttonText);

                return m_Buttons;
            }

            // 检查点是否在按钮区域内
            public bool Contains(Vector2 point)
            {
                return Bounds.Contains(point);
            }

            // 获取当前颜色（基于状态）
            public Color GetCurrentColor()
            {
                if (IsActive) return ActiveColor;
                if (IsHovered) return HoverColor;
                return NormalColor;
            }

            //悬停检测
            public void UpdateButtonHoverState(Vector2 cursorPosition)
            {
                IsHovered = Contains(cursorPosition);
            }
            //点击视觉处理
            public void ShowMouseClick(bool keyDown, Vector2 cursorPosition)
            {
                if (Contains(cursorPosition))
                {
                    if (keyDown)
                    {
                        IsActive = true;
                    }
                    else
                    {
                        IsActive = false;
                    }
                }
            }

            //点击指令执行
            public void HandleMouseClick(UIButton btn, bool click, Vector2 cursorPosition, IMyTextSurface lcd)
            {
                if (click)
                {
                    switch (btn.Id)
                    {
                        case "btn_RecallCurrent":
                            //StartMiningOperation();                       
                            ShowMessage(lcd, $"[{DateTime.Now}]\r\n - 控制台正在召回当前无人机……");
                            break;
                        case "btn_RecallAll":
                            //StopMiningOperation();
                            ShowMessage(lcd, $"[{DateTime.Now}]\r\n - 控制台正在召回所有无人机……");
                            break;
                        case "btn_Repair":
                            //ReturnToDock();
                            ShowMessage(lcd, $"[{DateTime.Now}]\r\n - 无人机维修投影已经打开！！！");
                            break;
                        case "btn_Refresh":
                            //ShowStatusReport();
                            ShowMessage(lcd, $"[{DateTime.Now}]\r\n - 已刷新当前无人机信息面板！");
                            break;
                    }
                }
            }
        }

        //输入监听器
        InputListener UserCtrlListener;
        public class InputListener
        {
            public Vector2 cumulative = new Vector2();    //光标累积位移,用于模拟鼠标移动轨迹
            List<IMyShipController> ctrls;
            IMyShipController m_activeController;
            IMyShipToolBase m_toolActivator;
            Func<int> m_tickGetter;                        //游戏刻获取器,用于时间基准

            Vector3 m_moveInd;                             //移动指示器状态
            Vector2 m_rotInd;                              //旋转指示器状态
            float m_rollInd;                               //翻滚指示器状态

            //获取当前控制的驾驶舱或控制器
            public IMyShipController GetControlledCockpit()
            {
                return m_activeController;
            }

            //输入预处理主算法 - 在每个游戏刻开始时调用
            public void PrepairBeforTick()
            {
                m_activeController = ctrls.Where(c => c.IsUnderControl).FirstOrDefault();

                //读取本地控制器状态
                if (m_activeController != null)
                {
                    m_moveInd = m_activeController.MoveIndicator;
                    m_moveInd.X = -m_moveInd.X;
                    m_moveInd.Z = -m_moveInd.Z;
                }
                else
                {
                    m_moveInd = Vector3D.Zero;
                }
                // 安全读取可选属性（使用空值传播）
                m_rotInd = m_activeController?.RotationIndicator ?? Vector2.Zero;
                m_rollInd = m_activeController?.RollIndicator ?? 0f;
            }

            // 获取驾驶舱显示面板
            public IMyTextSurface GetCockpitSurface(int screenIndex)
            {
                IMyTextSurfaceProvider c = m_activeController as IMyCockpit;
                if (c == null)
                {
                    c = ctrls.Where(x => x is IMyTextSurfaceProvider).FirstOrDefault() as IMyTextSurfaceProvider;
                }
                if (c != null)
                {
                    if (c.SurfaceCount > screenIndex) // 边界安全检查
                    {
                        return c.GetSurface(screenIndex);
                    }
                }
                return null;
            }

            //获取移动向量（WASD+Space+C）
            public Vector3 GetVector() => m_moveInd;
            //获取旋转向量（鼠标视角）
            public Vector2 GetRot() => m_rotInd;
            //获取翻滚状态（Q/E按键）
            public float GetRoll() => m_rollInd;

            // 输入历史记录 - 用于检测按键事件（按下、释放、双击）
            // 状态机设计：
            // - State 0: 按键释放状态
            // - State 1: 按键按下状态  
            // - State 2: 临时状态（用于双击检测）
            private class InputHistory
            {
                public string KeyName;           // 按键标识
                public int LastKeyDownStamp;     // 最后按下时间戳（游戏刻）
                public int state;                // 当前状态（0=释放, 1=按下, 2=临时）
            }

            List<InputHistory> m_history;        // 输入历史记录表

            //输入监听器构造函数
            public InputListener(List<IMyShipController> ctrlsToConsider, IMyShipToolBase toolActivator, Func<int> TickGetter)
            {
                ctrls = ctrlsToConsider;
                m_toolActivator = toolActivator;
                m_tickGetter = TickGetter;

                // 初始化按键历史记录表 - 预分配所有支持的按键
                m_history = new List<InputHistory>();

                //移动控制按键
                m_history.Add(new InputHistory { KeyName = "spacebar" });
                m_history.Add(new InputHistory { KeyName = "c" });
                m_history.Add(new InputHistory { KeyName = "q" });
                m_history.Add(new InputHistory { KeyName = "e" });

                m_history.Add(new InputHistory { KeyName = "w" });
                m_history.Add(new InputHistory { KeyName = "s" });
                m_history.Add(new InputHistory { KeyName = "a" });
                m_history.Add(new InputHistory { KeyName = "d" });

                m_history.Add(new InputHistory { KeyName = "tool" });
            }

            // 检测按键按下状态
            public bool CheckKeyDown(string keyName)
            {
                if (m_activeController != null)
                {
                    bool isKeyDown = false;

                    // 输入映射算法：虚拟按键 → 实际控制器状态
                    if ((keyName == "spacebar") && (m_moveInd.Y > 0)) isKeyDown = true;
                    if ((keyName == "c") && (m_moveInd.Y < 0)) isKeyDown = true;
                    if ((keyName == "e") && (m_rollInd > 0))        // E键 = 鼠标左键
                        isKeyDown = true;
                    if ((keyName == "q") && (m_rollInd < 0))        // Q键 = 鼠标右键
                        isKeyDown = true;
                    if ((keyName == "w") && (m_moveInd.Z < 0))      // 注意：Z轴方向约定
                        isKeyDown = true;
                    if ((keyName == "s") && (m_moveInd.Z > 0))
                        isKeyDown = true;
                    if ((keyName == "a") && (m_moveInd.X < 0))
                        isKeyDown = true;
                    if ((keyName == "d") && (m_moveInd.X > 0))
                        isKeyDown = true;
                    if ((keyName == "tool") && (m_toolActivator?.IsActivated == true))
                        isKeyDown = true;

                    return isKeyDown;
                }
                return false;
            }

            // 按键释放事件检测算法
            // 状态机流程：
            // 状态0 → [按键按下] → 状态1 → [按键释放] → 返回true & 状态0
            // 状态1 → [保持按下] → 状态1
            // 状态2 → [任意操作] → 状态0（异常恢复）
            public bool KeyReleased(string keyName)  //当前键按下
            {
                var currentKeyState = m_history.FirstOrDefault(h => h.KeyName == keyName);// O(n)查找，n=9（固定）
                if (CheckKeyDown(keyName))//当前按键按下
                {
                    if (currentKeyState.state == 0)
                    {
                        currentKeyState.state = 1;//当前按键标记为按下状态
                        currentKeyState.LastKeyDownStamp = m_tickGetter();  // 记录按下时间
                    }
                    if (currentKeyState.state == 2)
                    {
                        currentKeyState.state = 0;  //当前按键标记为初始状态
                    }
                    return false;                   //按下状态不触发释放事件
                }
                else                                //当前键释放
                {
                    if ((currentKeyState.state == 1) || (currentKeyState.state == 2))
                    {
                        currentKeyState.state = 0;    //当前按键标记为释放状态
                        return true;
                    }
                }
                return false;
            }

            // 双击事件检测入口
            // 算法：委托给状态更新函数处理
            public bool CheckDoubleTap(string keyName)
            {
                return KeyUpdateState(keyName, m_tickGetter(), CheckKeyDown(keyName));
            }

            // 按键状态更新核心算法 - 支持双击检测
            // 状态机设计：
            // 状态0（释放）→ 按下 → 状态1（第一次按下）→ 释放 → 状态2（等待第二次）
            // 状态2（等待）→ 快速按下 → 返回true（双击）& 状态0
            // 状态2（等待）→ 超时 → 状态0（单击）
            private bool KeyUpdateState(string keyName, int currenrTick, bool keyDown)
            {
                var currentKeyState = m_history.First(h => h.KeyName == keyName);
                if (keyDown)
                {
                    if (currentKeyState.state == 0)  //第一次按下
                    {
                        currentKeyState.state = 1;
                        currentKeyState.LastKeyDownStamp = currenrTick;
                    }
                    if (currentKeyState.state == 2)  //第二次快速按下 = 双击！
                    {
                        currentKeyState.state = 0;   //重置状态
                        return true;                 //返回双击事件
                    }
                    else                             //处理按键释放 
                    {
                        // 双击时间窗口检查：30个游戏刻（约0.5秒）
                        if (currenrTick - currentKeyState.LastKeyDownStamp < 30)
                        {
                            if (currentKeyState.state == 1) //第一次释放按键
                            {
                                currentKeyState.state = 2;  //进入等待第二次按下的状态 
                            }
                        }
                        else  //超时重置为单击 
                        {
                            currentKeyState.state = 0;
                        }
                    }
                }
                return false;
            }
        }

        // 辅助方法：加载面板
        public static MySprite AddPanel(
            string data,
            Vector2 position,
            Vector2 size,
            Color color,
            TextAlignment alignment,
            float cornerRadius
        )
        {
            var panel = new MySprite(SpriteType.TEXTURE)
            {
                Data = data,
                Position = position,
                Size = size,
                Color = color,
                Alignment = alignment,
                FontId = "white",
                RotationOrScale = cornerRadius
            };
            return panel;
        }
        // 辅助方法：添加文字
        public static MySprite AddText(
            string data,
            Vector2 position,
            Color color,
            TextAlignment alignment,
            float cornerRadius
        )
        {
            var text = new MySprite(SpriteType.TEXT)
            {
                Data = data,
                Position = position,
                Color = color,
                Alignment = alignment,
                FontId = "white",
                RotationOrScale = cornerRadius,
            };
            return text;
        }
        //信息交互
        private static void ShowMessage(IMyTextSurface lcd, string message)
        {
            if (lcd != null)
            {
                if (lcd.GetText().Length < 2000)
                {
                    message = message + "\r\n" + lcd.GetText();
                    lcd.WriteText(message);
                }
                else
                {
                    lcd.WriteText(message);
                }
            }
        }

        //定义圆形结构
        public struct CircleF
        {
            public Vector2 Center;
            public float Radius;

            public CircleF(Vector2 center, float radius)
            {
                Center = center;
                Radius = radius;
            }

            public CircleF(float centerX, float centerY, float radius)
            {
                Center = new Vector2(centerX, centerY);
                Radius = radius;
            }

            // 检查点是否在圆内
            public bool Contains(Vector2 point)
            {
                float distanceSquared = (point.X - Center.X) * (point.X - Center.X) +
                                       (point.Y - Center.Y) * (point.Y - Center.Y);
                return distanceSquared <= Radius * Radius;
            }
        }
    }
}
