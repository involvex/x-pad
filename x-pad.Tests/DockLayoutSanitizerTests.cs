using System.Collections.ObjectModel;
using Dock.Model.Avalonia.Controls;
using Dock.Model.Core;
using x_pad.Services;

namespace x_pad.Tests;

public class DockLayoutSanitizerTests
{
    [Fact]
    public void StripItemsSourceDocuments_removes_documents_from_Documents_dock()
    {
        var doc = new Document { Id = "doc-1", Title = "a.txt" };
        var documents = new DocumentDock
        {
            Id = "Documents",
            VisibleDockables = new ObservableCollection<IDockable> { doc },
            ActiveDockable = doc
        };
        var root = new RootDock
        {
            Id = "Root",
            VisibleDockables = new ObservableCollection<IDockable> { documents }
        };

        DockLayoutSanitizer.StripItemsSourceDocuments(root);

        Assert.Empty(documents.VisibleDockables!);
        Assert.Null(documents.ActiveDockable);
    }

    [Fact]
    public void StripItemsSourceDocuments_leaves_tool_docks_intact()
    {
        var tool = new Tool { Id = "Explorer", Title = "Explorer" };
        var tools = new ToolDock
        {
            Id = "ExplorerToolDock",
            VisibleDockables = new ObservableCollection<IDockable> { tool }
        };
        var documents = new DocumentDock
        {
            Id = "Documents",
            VisibleDockables = new ObservableCollection<IDockable>
            {
                new Document { Id = "doc-1", Title = "a.txt" }
            }
        };
        var root = new RootDock
        {
            Id = "Root",
            VisibleDockables = new ObservableCollection<IDockable> { tools, documents }
        };

        DockLayoutSanitizer.StripItemsSourceDocuments(root);

        Assert.Single(tools.VisibleDockables!);
        Assert.Same(tool, tools.VisibleDockables![0]);
        Assert.Empty(documents.VisibleDockables!);
    }

    [Fact]
    public void StripItemsSourceDocuments_skips_document_dock_without_Documents_id_or_ItemsSource()
    {
        var doc = new Document { Id = "doc-1", Title = "kept.txt" };
        var other = new DocumentDock
        {
            Id = "OtherDocs",
            VisibleDockables = new ObservableCollection<IDockable> { doc },
            ActiveDockable = doc
        };
        var root = new RootDock
        {
            Id = "Root",
            VisibleDockables = new ObservableCollection<IDockable> { other }
        };

        DockLayoutSanitizer.StripItemsSourceDocuments(root);

        Assert.Single(other.VisibleDockables!);
        Assert.Same(doc, other.ActiveDockable);
    }
}
