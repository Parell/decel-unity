namespace Decel.UI
{
    public class IndicatorOffScreen : Indicator
    {
        public IndicatorIconStyle style;
        public bool showArrow = true;
        public IndicatorArrowStyle arrowStyle;

        protected override void CreateIndicatorCanvas(IndicatorRenderer renderer)
        {
            IndicatorCanvasOffScreen indicatorCanvasOffScreen = new IndicatorCanvasOffScreen();
            indicatorCanvasOffScreen.Create(this, renderer);

            indicatorsCanvas.Add(renderer, indicatorCanvasOffScreen);
        }
    }
}