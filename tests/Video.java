package app.litedroid.probe;
import android.app.Activity;
import android.os.*;
import android.widget.VideoView;
import android.util.Log;
import android.media.MediaPlayer;

public class Video extends Activity {
    public void onCreate(Bundle state){
        super.onCreate(state);
        VideoView v=new VideoView(this);
        setContentView(v);
        String size=getIntent().getBooleanExtra("big",false)?"1080":"720";
        v.setOnErrorListener((mp,a,b)->{Log.e("LiteProbe","ERROR "+a+" "+b);return true;});
        v.setOnInfoListener((mp,a,b)->{Log.i("LiteProbe","info "+a+" "+b);return false;});
        v.setOnPreparedListener(mp->{
            Log.i("LiteProbe","prepared "+mp.getVideoWidth()+"x"+mp.getVideoHeight());
            v.start();
            v.postDelayed(()->{
                if(isFinishing()||!v.isPlaying())return;
                Log.i("LiteProbe","position_ms="+v.getCurrentPosition());
                PersistableBundle metrics=mp.getMetrics();
                if(metrics!=null)for(String key:metrics.keySet())Log.i("LiteProbe",key+"="+metrics.get(key));
            },14500);
        });
        v.setOnCompletionListener(mp->Log.i("LiteProbe","ended"));
        v.setVideoPath("http://10.0.2.2:18762/"+size+".m3u8");
    }
}
