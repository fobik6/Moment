using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media.Imaging;

namespace Moment {
public partial class MainWindow {
 List<Memory> carouselPhotos=new List<Memory>();string selectedPhotoId;int photoIndex;
 static BitmapSource LoadPhotoPreview(string path,int width){var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.DecodePixelWidth=width;image.UriSource=new Uri(path);image.EndInit();image.Freeze();return image;}
 void UpdatePhotoCarousel(){carouselPhotos=Visible().Where(x=>x.IsPhoto).ToList();int found=carouselPhotos.FindIndex(x=>x.Id==selectedPhotoId);photoIndex=found>=0?found:Math.Max(0,Math.Min(photoIndex,carouselPhotos.Count-1));ShowPhoto(false);}
 void MovePhoto(int direction){if(carouselPhotos.Count<2)return;photoIndex=(photoIndex+direction+carouselPhotos.Count)%carouselPhotos.Count;ShowPhoto(true);}
 void ShowPhoto(bool animate){if(carouselPhotos.Count==0){selectedPhotoId=null;RefreshPhotoInspector();return;}photoIndex=Math.Max(0,Math.Min(photoIndex,carouselPhotos.Count-1));selectedPhotoId=carouselPhotos[photoIndex].Id;RefreshPhotoInspector();}
 public static void VerifyCarousel(string folder,string sample){System.IO.Directory.CreateDirectory(folder);var library=new Library(folder);new Preferences{Feedback=false}.Save(folder);for(int i=0;i<3;i++){var imported=library.Import(sample);imported.Name="照片 "+(i+1);imported.Added=DateTime.Today.AddMinutes(i);imported.Favorite=i==1;}library.Save();var window=new MainWindow(library);window.RemoveOpeningForPreview();if(window.carouselPhotos.Count!=3)throw new Exception("Photo selection list failed");string first=window.selectedPhotoId;window.MovePhoto(1);if(window.selectedPhotoId==first)throw new Exception("Next photo selection did not change");window.MovePhoto(-1);if(window.selectedPhotoId!=first)throw new Exception("Previous photo selection failed");window.MovePhoto(-1);if(window.photoIndex!=2)throw new Exception("Photo selection wrapping failed");SettingsVerification.Render(window,1200,820,System.IO.Path.Combine(folder,"gallery-without-preview.png"));window.favorites=true;window.Refresh();if(window.carouselPhotos.Count!=1)throw new Exception("Favorite photo selection failed");window.favorites=false;window.Refresh();library.RemoveMemories(x=>x.Id==window.selectedPhotoId);window.Refresh();if(window.carouselPhotos.Count!=2||window.carouselPhotos.All(x=>x.Id!=window.selectedPhotoId))throw new Exception("Selected-photo removal failed");library.RemoveMemories(x=>true);window.Refresh();if(window.carouselPhotos.Count!=0||window.selectedPhotoId!=null)throw new Exception("Empty-photo selection failed");window.Close();System.IO.File.WriteAllText(System.IO.Path.Combine(folder,"carousel-tests.txt"),"PASS: photo selection state, next/previous internal navigation, wraparound, favorite filtering, selected-photo removal, empty cleanup, and gallery layout without the large preview panel.");}
}
}
