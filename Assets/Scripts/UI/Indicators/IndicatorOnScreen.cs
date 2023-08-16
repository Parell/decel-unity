namespace Decel.UI
{
    public class IndicatorOnScreen : Indicator
    {
        public IndicatorIconStyle style;

        protected override void CreateIndicatorCanvas(IndicatorRenderer renderer)
        {
            IndicatorCanvasOnScreen indicatorCanvasOnScreen = new IndicatorCanvasOnScreen();
            indicatorCanvasOnScreen.Create(this, renderer);

            indicatorsCanvas.Add(renderer, indicatorCanvasOnScreen);
        }
    }
}