namespace Room
{
    public class OpponentPostureController : PostureController
    {
        protected override FieldController Owner => OpponentController.Instance;
    }
}
