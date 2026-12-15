using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using LogicSim.Engine;
using LogicSim.Models;

namespace LogicSim
{
    public partial class MainWindow : Window
    {
        private SimulationEngine engine;
        private bool isDragging = false;
        private Point clickPosition;
        private UIElement draggedElement;
        
        private bool isDrawingWire = false;
        private Line currentWireLine;
        private Ellipse currentStartPinNode;
        private List<Tuple<Line, Ellipse, Ellipse, Wire>> visualWires = new List<Tuple<Line, Ellipse, Ellipse, Wire>>();
        
        private bool isPanning = false;
        private Point panStart;
        
        private Dictionary<LogicComponent, Rectangle> componentVisuals = new Dictionary<LogicComponent, Rectangle>();
        private DispatcherTimer simulationTimer;

        private object selectedItem = null;

        public MainWindow()
        {
            InitializeComponent();
            engine = new SimulationEngine();
            LogicCanvas.MouseLeftButtonDown += LogicCanvas_MouseLeftButtonDown;
            LogicCanvas.MouseMove += LogicCanvas_MouseMove;
            LogicCanvas.MouseLeftButtonUp += LogicCanvas_MouseLeftButtonUp;
            
            CanvasContainer.MouseWheel += CanvasContainer_MouseWheel;
            CanvasContainer.MouseDown += CanvasContainer_MouseDown;
            CanvasContainer.MouseMove += CanvasContainer_MouseMove;
            CanvasContainer.MouseUp += CanvasContainer_MouseUp;
            
            simulationTimer = new DispatcherTimer();
            simulationTimer.Interval = TimeSpan.FromMilliseconds(50);
            simulationTimer.Tick += SimulationTimer_Tick;
            simulationTimer.Start();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.Key == Key.Delete && selectedItem != null)
            {
                if (selectedItem is LogicComponent comp)
                {
                    engine.Components.Remove(comp);
                    if (componentVisuals.TryGetValue(comp, out var rect))
                    {
                        var parent = (Canvas)VisualTreeHelper.GetParent(rect);
                        LogicCanvas.Children.Remove(parent);
                        componentVisuals.Remove(comp);
                    }
                    
                    var wiresToRemove = new List<Tuple<Line, Ellipse, Ellipse, Wire>>();
                    foreach (var vw in visualWires)
                    {
                        if (comp.Inputs.Contains(vw.Item4.Target) || comp.Outputs.Contains(vw.Item4.Source))
                        {
                            wiresToRemove.Add(vw);
                        }
                    }
                    foreach (var vw in wiresToRemove)
                    {
                        engine.Wires.Remove(vw.Item4);
                        visualWires.Remove(vw);
                        LogicCanvas.Children.Remove(vw.Item1);
                    }
                    selectedItem = null;
                }
                else if (selectedItem is Tuple<Line, Ellipse, Ellipse, Wire> vw)
                {
                    engine.Wires.Remove(vw.Item4);
                    visualWires.Remove(vw);
                    LogicCanvas.Children.Remove(vw.Item1);
                    selectedItem = null;
                }
            }
        }

        private void SetSelection(object item)
        {
            selectedItem = item;
        }

        private void LogicCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            SetSelection(null);
        }

        private void CanvasContainer_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            double zoomFactor = e.Delta > 0 ? 1.1 : 1.0 / 1.1;
            Point mousePos = e.GetPosition(LogicCanvas);

            double dx = mousePos.X * (CanvasScale.ScaleX * zoomFactor - CanvasScale.ScaleX);
            double dy = mousePos.Y * (CanvasScale.ScaleY * zoomFactor - CanvasScale.ScaleY);
            
            CanvasScale.ScaleX *= zoomFactor;
            CanvasScale.ScaleY *= zoomFactor;
            
            CanvasTranslate.X -= dx;
            CanvasTranslate.Y -= dy;
        }

        private void CanvasContainer_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.MiddleButton == MouseButtonState.Pressed)
            {
                isPanning = true;
                panStart = e.GetPosition(CanvasContainer);
                CanvasContainer.CaptureMouse();
            }
        }

        private void CanvasContainer_MouseMove(object sender, MouseEventArgs e)
        {
            if (isPanning)
            {
                Point currentPos = e.GetPosition(CanvasContainer);
                double dx = currentPos.X - panStart.X;
                double dy = currentPos.Y - panStart.Y;

                CanvasTranslate.X += dx;
                CanvasTranslate.Y += dy;

                panStart = currentPos;
            }
        }

        private void CanvasContainer_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (isPanning && e.MiddleButton == MouseButtonState.Released)
            {
                isPanning = false;
                CanvasContainer.ReleaseMouseCapture();
            }
        }

        private void SimulationTimer_Tick(object sender, EventArgs e)
        {
            engine.Update();
            UpdateVisuals();
        }

        private void UpdateVisuals()
        {
            foreach (var kvp in componentVisuals)
            {
                if (kvp.Key is OutputLED led)
                {
                    kvp.Value.Fill = led.IsLit ? Brushes.Red : Brushes.DarkRed;
                }

                if (selectedItem == kvp.Key)
                {
                    kvp.Value.Stroke = Brushes.Cyan;
                    if (kvp.Value.Effect == null)
                    {
                        kvp.Value.Effect = new DropShadowEffect
                        {
                            Color = Colors.Cyan,
                            BlurRadius = 15,
                            ShadowDepth = 0
                        };
                    }
                }
                else
                {
                    kvp.Value.Stroke = Brushes.White;
                    kvp.Value.Effect = null;
                }

                var container = (Canvas)VisualTreeHelper.GetParent(kvp.Value);
                foreach (var child in container.Children)
                {
                    if (child is Ellipse el && el.Tag is Pin pin)
                    {
                        string newText = "State: " + (pin.State ? "1" : "0");
                        if (el.ToolTip as string != newText)
                        {
                            el.ToolTip = newText;
                        }
                    }
                }
            }

            foreach (var vw in visualWires)
            {
                if (selectedItem == vw)
                {
                    vw.Item1.Stroke = Brushes.Cyan;
                    if (vw.Item1.Effect == null)
                    {
                        vw.Item1.Effect = new DropShadowEffect
                        {
                            Color = Colors.Cyan,
                            BlurRadius = 10,
                            ShadowDepth = 0
                        };
                    }
                }
                else
                {
                    vw.Item1.Stroke = vw.Item4.Source.State ? Brushes.LimeGreen : Brushes.Gray;
                    vw.Item1.Effect = null;
                }
            }
        }

        private void BtnAnd_Click(object sender, RoutedEventArgs e)
        {
            var gate = new GateAND();
            gate.Inputs.Add(new Pin());
            gate.Inputs.Add(new Pin());
            gate.Outputs.Add(new Pin());
            SpawnComponent(gate);
        }

        private void BtnOr_Click(object sender, RoutedEventArgs e)
        {
            var gate = new GateOR();
            gate.Inputs.Add(new Pin());
            gate.Inputs.Add(new Pin());
            gate.Outputs.Add(new Pin());
            SpawnComponent(gate);
        }

        private void BtnNot_Click(object sender, RoutedEventArgs e)
        {
            var gate = new GateNOT();
            gate.Inputs.Add(new Pin());
            gate.Outputs.Add(new Pin());
            SpawnComponent(gate);
        }

        private void BtnXor_Click(object sender, RoutedEventArgs e)
        {
            var gate = new GateXOR();
            gate.Inputs.Add(new Pin());
            gate.Inputs.Add(new Pin());
            gate.Outputs.Add(new Pin());
            SpawnComponent(gate);
        }

        private void BtnNand_Click(object sender, RoutedEventArgs e)
        {
            var gate = new GateNAND();
            gate.Inputs.Add(new Pin());
            gate.Inputs.Add(new Pin());
            gate.Outputs.Add(new Pin());
            SpawnComponent(gate);
        }

        private void BtnNor_Click(object sender, RoutedEventArgs e)
        {
            var gate = new GateNOR();
            gate.Inputs.Add(new Pin());
            gate.Inputs.Add(new Pin());
            gate.Outputs.Add(new Pin());
            SpawnComponent(gate);
        }

        private void BtnSwitch_Click(object sender, RoutedEventArgs e)
        {
            var switchComp = new InputSwitch();
            switchComp.Outputs.Add(new Pin());
            SpawnComponent(switchComp);
        }

        private void BtnLed_Click(object sender, RoutedEventArgs e)
        {
            var led = new OutputLED();
            led.Inputs.Add(new Pin());
            SpawnComponent(led);
        }

        private void BtnClock_Click(object sender, RoutedEventArgs e)
        {
            var clock = new Clock();
            clock.Outputs.Add(new Pin());
            SpawnComponent(clock);
        }

        private void BtnDFlipFlop_Click(object sender, RoutedEventArgs e)
        {
            var ff = new DFlipFlop();
            ff.Inputs.Add(new Pin());
            ff.Inputs.Add(new Pin());
            ff.Outputs.Add(new Pin());
            SpawnComponent(ff);
        }

        private void MenuClearCanvas_Click(object sender, RoutedEventArgs e)
        {
            var result = MessageBox.Show("Are you sure you want to clear the canvas?", "Clear Canvas", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (result == MessageBoxResult.Yes)
            {
                engine.Components.Clear();
                engine.Wires.Clear();
                componentVisuals.Clear();
                visualWires.Clear();
                LogicCanvas.Children.Clear();
                selectedItem = null;
                
                isDragging = false;
                draggedElement = null;
                isDrawingWire = false;
                currentWireLine = null;
                currentStartPinNode = null;
            }
        }

        private void MenuSave_Click(object sender, RoutedEventArgs e)
        {
            SaveFileDialog sfd = new SaveFileDialog();
            sfd.Filter = "JSON file (*.json)|*.json";
            if (sfd.ShowDialog() == true)
            {
                try
                {
                    var data = new CircuitData();
                    foreach (var comp in engine.Components)
                    {
                        var cd = new ComponentData();
                        cd.Type = comp.GetType().Name;
                        var rect = componentVisuals[comp];
                        var container = (Canvas)VisualTreeHelper.GetParent(rect);
                        cd.X = Canvas.GetLeft(container);
                        cd.Y = Canvas.GetTop(container);
                        if (comp is InputSwitch sw) cd.IsOn = sw.IsOn;
                        data.Components.Add(cd);
                    }

                    foreach (var wire in engine.Wires)
                    {
                        var wd = new WireData();
                        var sourceLoc = FindPinLocation(wire.Source);
                        var targetLoc = FindPinLocation(wire.Target);
                        
                        if (sourceLoc != null && targetLoc != null)
                        {
                            wd.SourceComponentIndex = sourceLoc.Item1;
                            wd.SourcePinIndex = sourceLoc.Item2;
                            wd.TargetComponentIndex = targetLoc.Item1;
                            wd.TargetPinIndex = targetLoc.Item2;
                            data.Wires.Add(wd);
                        }
                    }

                    string json = JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true });
                    File.WriteAllText(sfd.FileName, json);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Error saving file: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void MenuLoad_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog ofd = new OpenFileDialog();
            ofd.Filter = "JSON file (*.json)|*.json";
            if (ofd.ShowDialog() == true)
            {
                try
                {
                    string json = File.ReadAllText(ofd.FileName);
                    var data = JsonSerializer.Deserialize<CircuitData>(json);

                    if (data != null)
                    {
                        engine.Components.Clear();
                        engine.Wires.Clear();
                        componentVisuals.Clear();
                        visualWires.Clear();
                        LogicCanvas.Children.Clear();
                        selectedItem = null;
                        isDragging = false;
                        draggedElement = null;
                        isDrawingWire = false;
                        currentWireLine = null;
                        currentStartPinNode = null;

                        foreach (var cd in data.Components)
                        {
                            LogicComponent comp = null;
                            switch (cd.Type)
                            {
                                case "GateAND": comp = new GateAND(); comp.Inputs.Add(new Pin()); comp.Inputs.Add(new Pin()); comp.Outputs.Add(new Pin()); break;
                                case "GateOR": comp = new GateOR(); comp.Inputs.Add(new Pin()); comp.Inputs.Add(new Pin()); comp.Outputs.Add(new Pin()); break;
                                case "GateNOT": comp = new GateNOT(); comp.Inputs.Add(new Pin()); comp.Outputs.Add(new Pin()); break;
                                case "GateXOR": comp = new GateXOR(); comp.Inputs.Add(new Pin()); comp.Inputs.Add(new Pin()); comp.Outputs.Add(new Pin()); break;
                                case "GateNAND": comp = new GateNAND(); comp.Inputs.Add(new Pin()); comp.Inputs.Add(new Pin()); comp.Outputs.Add(new Pin()); break;
                                case "GateNOR": comp = new GateNOR(); comp.Inputs.Add(new Pin()); comp.Inputs.Add(new Pin()); comp.Outputs.Add(new Pin()); break;
                                case "InputSwitch": 
                                    var sw = new InputSwitch(); 
                                    sw.Outputs.Add(new Pin()); 
                                    sw.IsOn = cd.IsOn; 
                                    comp = sw; 
                                    break;
                                case "OutputLED": comp = new OutputLED(); comp.Inputs.Add(new Pin()); break;
                                case "Clock": comp = new Clock(); comp.Outputs.Add(new Pin()); break;
                                case "DFlipFlop": comp = new DFlipFlop(); comp.Inputs.Add(new Pin()); comp.Inputs.Add(new Pin()); comp.Outputs.Add(new Pin()); break;
                            }
                            
                            if (comp != null)
                            {
                                SpawnComponent(comp);
                                var rect = componentVisuals[comp];
                                var container = (Canvas)VisualTreeHelper.GetParent(rect);
                                Canvas.SetLeft(container, cd.X);
                                Canvas.SetTop(container, cd.Y);
                            }
                        }

                        foreach (var wd in data.Wires)
                        {
                            if (wd.SourceComponentIndex >= 0 && wd.SourceComponentIndex < engine.Components.Count &&
                                wd.TargetComponentIndex >= 0 && wd.TargetComponentIndex < engine.Components.Count)
                            {
                                var sourceComp = engine.Components[wd.SourceComponentIndex];
                                var targetComp = engine.Components[wd.TargetComponentIndex];

                                if (wd.SourcePinIndex >= 0 && wd.SourcePinIndex < sourceComp.Outputs.Count &&
                                    wd.TargetPinIndex >= 0 && wd.TargetPinIndex < targetComp.Inputs.Count)
                                {
                                    var sourcePin = sourceComp.Outputs[wd.SourcePinIndex];
                                    var targetPin = targetComp.Inputs[wd.TargetPinIndex];

                                    var wire = new Wire { Source = sourcePin, Target = targetPin };
                                    engine.Wires.Add(wire);

                                    var sourceRect = componentVisuals[sourceComp];
                                    var sourceContainer = (Canvas)VisualTreeHelper.GetParent(sourceRect);
                                    Ellipse startNode = null;
                                    foreach (var child in sourceContainer.Children)
                                    {
                                        if (child is Ellipse el && el.Tag == sourcePin)
                                        {
                                            startNode = el;
                                            break;
                                        }
                                    }

                                    var targetRect = componentVisuals[targetComp];
                                    var targetContainer = (Canvas)VisualTreeHelper.GetParent(targetRect);
                                    Ellipse targetNode = null;
                                    foreach (var child in targetContainer.Children)
                                    {
                                        if (child is Ellipse el && el.Tag == targetPin)
                                        {
                                            targetNode = el;
                                            break;
                                        }
                                    }

                                    if (startNode != null && targetNode != null)
                                    {
                                        var line = new Line
                                        {
                                            Stroke = Brushes.White,
                                            StrokeThickness = 2
                                        };
                                        LogicCanvas.Children.Add(line);
                                        
                                        var vw = new Tuple<Line, Ellipse, Ellipse, Wire>(line, startNode, targetNode, wire);
                                        visualWires.Add(vw);
                                        
                                        line.Tag = vw;
                                        line.MouseLeftButtonDown += (s, ev) =>
                                        {
                                            ev.Handled = true;
                                            SetSelection(vw);
                                        };
                                    }
                                }
                            }
                        }
                        LogicCanvas.UpdateLayout();
                        UpdateVisualWires();
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Error loading file: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private Tuple<int, int> FindPinLocation(Pin pin)
        {
            for (int i = 0; i < engine.Components.Count; i++)
            {
                var comp = engine.Components[i];
                for (int j = 0; j < comp.Outputs.Count; j++)
                {
                    if (comp.Outputs[j] == pin) return new Tuple<int, int>(i, j);
                }
                for (int j = 0; j < comp.Inputs.Count; j++)
                {
                    if (comp.Inputs[j] == pin) return new Tuple<int, int>(i, j);
                }
            }
            return null;
        }

        private void SpawnComponent(LogicComponent component)
        {
            engine.Components.Add(component);
            
            var container = new Canvas
            {
                Width = 80,
                Height = 40,
                Background = Brushes.Transparent,
                Tag = component
            };

            var rect = new Rectangle
            {
                Width = 60,
                Height = 40,
                Stroke = Brushes.White,
                StrokeThickness = 2,
                RadiusX = 5,
                RadiusY = 5
            };
            Canvas.SetLeft(rect, 10);
            Canvas.SetTop(rect, 0);

            if (component is InputSwitch switchComp)
            {
                rect.Fill = switchComp.IsOn ? Brushes.LimeGreen : Brushes.DimGray;
                container.MouseRightButtonDown += (s, e) =>
                {
                    e.Handled = true;
                    switchComp.IsOn = !switchComp.IsOn;
                    rect.Fill = switchComp.IsOn ? Brushes.LimeGreen : Brushes.DimGray;
                };
            }
            else if (component is OutputLED)
            {
                rect.Fill = Brushes.DarkRed;
            }
            else
            {
                rect.Fill = (SolidColorBrush)(new BrushConverter().ConvertFrom("#2D2D30"));
            }

            componentVisuals[component] = rect;

            var text = new TextBlock
            {
                Text = component.GetType().Name.Replace("Gate", "").Replace("Input", "").Replace("Output", ""),
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White
            };
            text.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(text, 10 + (60 - text.DesiredSize.Width) / 2);
            Canvas.SetTop(text, (40 - text.DesiredSize.Height) / 2);

            container.Children.Add(rect);
            container.Children.Add(text);

            for (int i = 0; i < component.Inputs.Count; i++)
            {
                var pinNode = new Ellipse
                {
                    Width = 10,
                    Height = 10,
                    Fill = Brushes.DarkGray,
                    Stroke = Brushes.White,
                    StrokeThickness = 1,
                    Tag = component.Inputs[i]
                };
                double yPos = (40.0 / (component.Inputs.Count + 1)) * (i + 1) - 5;
                Canvas.SetLeft(pinNode, 5);
                Canvas.SetTop(pinNode, yPos);
                pinNode.MouseLeftButtonDown += PinNode_MouseLeftButtonDown;
                container.Children.Add(pinNode);
            }

            for (int i = 0; i < component.Outputs.Count; i++)
            {
                var pinNode = new Ellipse
                {
                    Width = 10,
                    Height = 10,
                    Fill = Brushes.DarkGray,
                    Stroke = Brushes.White,
                    StrokeThickness = 1,
                    Tag = component.Outputs[i]
                };
                double yPos = (40.0 / (component.Outputs.Count + 1)) * (i + 1) - 5;
                Canvas.SetLeft(pinNode, 65);
                Canvas.SetTop(pinNode, yPos);
                pinNode.MouseLeftButtonDown += PinNode_MouseLeftButtonDown;
                container.Children.Add(pinNode);
            }

            container.MouseLeftButtonDown += Container_MouseLeftButtonDown;
            container.MouseMove += Container_MouseMove;
            container.MouseLeftButtonUp += Container_MouseLeftButtonUp;

            Canvas.SetLeft(container, 300);
            Canvas.SetTop(container, 250);
            LogicCanvas.Children.Add(container);
        }

        private void PinNode_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            isDrawingWire = true;
            currentStartPinNode = (Ellipse)sender;

            Point center = currentStartPinNode.TranslatePoint(new Point(currentStartPinNode.Width / 2, currentStartPinNode.Height / 2), LogicCanvas);

            currentWireLine = new Line
            {
                Stroke = Brushes.White,
                StrokeThickness = 2,
                X1 = center.X,
                Y1 = center.Y,
                X2 = center.X,
                Y2 = center.Y,
                IsHitTestVisible = false
            };

            LogicCanvas.Children.Add(currentWireLine);
            LogicCanvas.CaptureMouse();
        }

        private void LogicCanvas_MouseMove(object sender, MouseEventArgs e)
        {
            if (isDrawingWire && currentWireLine != null)
            {
                Point currentPos = e.GetPosition(LogicCanvas);
                currentWireLine.X2 = currentPos.X;
                currentWireLine.Y2 = currentPos.Y;
            }
        }

        private void LogicCanvas_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (isDrawingWire)
            {
                isDrawingWire = false;
                LogicCanvas.ReleaseMouseCapture();

                Point pt = e.GetPosition(LogicCanvas);
                Ellipse targetEllipse = null;

                HitTestResult result = VisualTreeHelper.HitTest(LogicCanvas, pt);
                if (result != null && result.VisualHit is Ellipse el && el != currentStartPinNode && el.Tag is Pin)
                {
                    targetEllipse = el;
                }
                else
                {
                    double bestDist = 20.0;
                    foreach (var kvp in componentVisuals)
                    {
                        var container = (Canvas)VisualTreeHelper.GetParent(kvp.Value);
                        if (container != null)
                        {
                            foreach (var child in container.Children)
                            {
                                if (child is Ellipse pinEl && pinEl != currentStartPinNode && pinEl.Tag is Pin)
                                {
                                    Point center = pinEl.TranslatePoint(new Point(pinEl.Width / 2, pinEl.Height / 2), LogicCanvas);
                                    double dist = Math.Sqrt(Math.Pow(center.X - pt.X, 2) + Math.Pow(center.Y - pt.Y, 2));
                                    if (dist < bestDist)
                                    {
                                        bestDist = dist;
                                        targetEllipse = pinEl;
                                    }
                                }
                            }
                        }
                    }
                }

                if (targetEllipse != null && targetEllipse.Tag is Pin targetPin && currentStartPinNode.Tag is Pin startPin)
                {
                    Pin sourcePin = null;
                    Pin destPin = null;

                    bool isStartOutput = false;
                    bool isTargetInput = false;

                    foreach (var comp in engine.Components)
                    {
                        if (comp.Outputs.Contains(startPin)) isStartOutput = true;
                        if (comp.Inputs.Contains(targetPin)) isTargetInput = true;
                    }

                    if (isStartOutput && isTargetInput)
                    {
                        sourcePin = startPin;
                        destPin = targetPin;
                    }
                    else
                    {
                        bool isStartInput = false;
                        bool isTargetOutput = false;

                        foreach (var comp in engine.Components)
                        {
                            if (comp.Inputs.Contains(startPin)) isStartInput = true;
                            if (comp.Outputs.Contains(targetPin)) isTargetOutput = true;
                        }

                        if (isStartInput && isTargetOutput)
                        {
                            sourcePin = targetPin;
                            destPin = startPin;
                        }
                    }

                    if (sourcePin != null && destPin != null)
                    {
                        var wire = new Wire { Source = sourcePin, Target = destPin };
                        engine.Wires.Add(wire);

                        currentWireLine.IsHitTestVisible = true;
                        var vw = new Tuple<Line, Ellipse, Ellipse, Wire>(currentWireLine, currentStartPinNode, targetEllipse, wire);
                        visualWires.Add(vw);
                        
                        currentWireLine.Tag = vw;
                        currentWireLine.MouseLeftButtonDown += (s, ev) =>
                        {
                            ev.Handled = true;
                            SetSelection(vw);
                        };

                        UpdateVisualWires();

                        currentWireLine = null;
                        currentStartPinNode = null;
                        return;
                    }
                }

                LogicCanvas.Children.Remove(currentWireLine);
                currentWireLine = null;
                currentStartPinNode = null;
            }
        }

        private void UpdateVisualWires()
        {
            foreach (var vw in visualWires)
            {
                Point p1 = vw.Item2.TranslatePoint(new Point(vw.Item2.Width / 2, vw.Item2.Height / 2), LogicCanvas);
                vw.Item1.X1 = p1.X;
                vw.Item1.Y1 = p1.Y;

                Point p2 = vw.Item3.TranslatePoint(new Point(vw.Item3.Width / 2, vw.Item3.Height / 2), LogicCanvas);
                vw.Item1.X2 = p2.X;
                vw.Item1.Y2 = p2.Y;
            }
        }

        private void Container_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            isDragging = true;
            draggedElement = (UIElement)sender;
            clickPosition = e.GetPosition(draggedElement);
            draggedElement.CaptureMouse();
            SetSelection(((FrameworkElement)sender).Tag);
        }

        private void Container_MouseMove(object sender, MouseEventArgs e)
        {
            if (isDragging && draggedElement != null)
            {
                Point currentPosition = e.GetPosition(LogicCanvas);
                Canvas.SetLeft(draggedElement, currentPosition.X - clickPosition.X);
                Canvas.SetTop(draggedElement, currentPosition.Y - clickPosition.Y);
                UpdateVisualWires();
            }
        }

        private void Container_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (isDragging && draggedElement != null)
            {
                isDragging = false;
                draggedElement.ReleaseMouseCapture();
                draggedElement = null;
            }
        }
    }
}
