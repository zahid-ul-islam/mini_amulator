package app.litedroid.home;

import android.app.Activity;
import android.content.Intent;
import android.graphics.Bitmap;
import android.net.Uri;
import android.os.Bundle;
import android.view.*;
import android.view.inputmethod.*;
import android.webkit.*;
import android.widget.*;
import android.text.InputType;

public class Browser extends Activity {
    WebView web;
    EditText address;
    LinearLayout layout;
    View video;
    WebChromeClient.CustomViewCallback closeVideo;
    int dp(int i){return Math.round(i*getResources().getDisplayMetrics().density);}
    void navigate(String url) {
        if(url==null || url.trim().isEmpty()) {address.requestFocus(); return;}
        url=url.trim();
        if(!url.contains(":")) url="https://"+url;
        Uri uri=Uri.parse(url);
        if(!"https".equalsIgnoreCase(uri.getScheme()) || uri.getHost()==null) {
            address.setError("Enter an HTTPS address"); return;
        }
        ((InputMethodManager)getSystemService(INPUT_METHOD_SERVICE)).hideSoftInputFromWindow(address.getWindowToken(),0);
        web.requestFocus();
        web.loadUrl(url);
    }
    @Override public void onCreate(Bundle state) {
        super.onCreate(state);
        layout=new LinearLayout(this);
        layout.setOrientation(LinearLayout.VERTICAL);
        layout.setBackgroundColor(0xff10151c);
        LinearLayout bar=new LinearLayout(this);
        bar.setPadding(dp(10),0,dp(6),0);
        address=new EditText(this);
        address.setTextSize(15);
        address.setSingleLine();
        address.setHint("Enter an HTTPS address");
        address.setSelectAllOnFocus(true);
        address.setInputType(InputType.TYPE_CLASS_TEXT|InputType.TYPE_TEXT_VARIATION_URI);
        address.setImeOptions(EditorInfo.IME_ACTION_GO);
        address.setOnEditorActionListener((v,id,e)->{navigate(address.getText().toString());return true;});
        bar.addView(address,new LinearLayout.LayoutParams(0,-1,1));
        Button go=new Button(this);
        go.setText("Go");
        go.setOnClickListener(v->navigate(address.getText().toString()));
        bar.addView(go,dp(66),-1);
        layout.addView(bar,-1,dp(52));
        web=new WebView(this);
        web.setBackgroundColor(0xff151d27);
        WebSettings s=web.getSettings();
        s.setJavaScriptEnabled(true);
        s.setDomStorageEnabled(true);
        s.setAllowFileAccess(false);
        s.setAllowContentAccess(false);
        s.setMixedContentMode(WebSettings.MIXED_CONTENT_NEVER_ALLOW);
        s.setBuiltInZoomControls(true);
        s.setDisplayZoomControls(false);
        web.setWebViewClient(new WebViewClient(){
            @Override public boolean shouldOverrideUrlLoading(WebView w,WebResourceRequest r) {
                return !"https".equalsIgnoreCase(r.getUrl().getScheme());
            }
            @Override public void onPageStarted(WebView v,String url,Bitmap icon){ address.setText(url); }
            @Override public void onPageFinished(WebView v,String url){ if(!address.hasFocus())address.setText(url); }
        });
        web.setWebChromeClient(new WebChromeClient(){
            @Override public void onShowCustomView(View v,CustomViewCallback c){
                if(video!=null){c.onCustomViewHidden();return;}
                video=v; closeVideo=c;
                layout.setVisibility(View.GONE);
                addContentView(v,new ViewGroup.LayoutParams(-1,-1));
                getWindow().getDecorView().setSystemUiVisibility(5894);
            }
            @Override public void onHideCustomView(){exitVideo();}
        });
        layout.addView(web,-1,-1);
        setContentView(layout);
        if(state!=null)web.restoreState(state); else navigate(getIntent().getDataString());
    }
    void exitVideo(){
        if(video==null)return;
        ((ViewGroup)video.getParent()).removeView(video);
        video=null;
        layout.setVisibility(View.VISIBLE);
        getWindow().getDecorView().setSystemUiVisibility(0);
        closeVideo.onCustomViewHidden();
    }
    @Override protected void onNewIntent(Intent intent){super.onNewIntent(intent);setIntent(intent);if(intent.getData()!=null)navigate(intent.getDataString());}
    @Override public void onBackPressed(){if(video!=null)exitVideo();else if(web.canGoBack())web.goBack();else super.onBackPressed();}
    @Override protected void onSaveInstanceState(Bundle state){super.onSaveInstanceState(state);web.saveState(state);}
    @Override protected void onPause(){web.onPause();super.onPause();}
    @Override protected void onResume(){super.onResume();web.onResume();}
    @Override protected void onDestroy(){exitVideo();layout.removeView(web);web.destroy();super.onDestroy();}
}
