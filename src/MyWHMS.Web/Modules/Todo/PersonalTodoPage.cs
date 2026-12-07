using Serenity.Navigation;
using Page = MyWHMS.Todo.Pages.PersonalTodoPage;

[assembly: NavigationLink(2500, "My Checklists", typeof(Page), icon: "fa-check-square-o")]

namespace MyWHMS.Todo.Pages;

[PageAuthorize]
public sealed class PersonalTodoPage : Controller
{
    [HttpGet, Route("Todo/PersonalTodo")]
    public ActionResult Index() => View(MVC.Views.Todo.PersonalTodoPage);
}
